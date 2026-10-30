"""Reference-image benchmark through the real webcam websocket (not laptop Wi-Fi)."""
import argparse
import base64
import json
import os
from pathlib import Path
import ssl
from time import perf_counter

import cv2
import httpx
import numpy as np
from websockets.sync.client import connect


def prepare(path):
    frame = cv2.imread(str(path))
    h, w = frame.shape[:2]
    scale = min(1, 1280 / w, 720 / h)
    frame = cv2.resize(frame, (round(w * scale), round(h * scale)))
    started = perf_counter()
    ok, jpeg = cv2.imencode('.jpg', frame, [cv2.IMWRITE_JPEG_QUALITY, 85])
    assert ok
    payload = 'data:image/jpeg;base64,' + base64.b64encode(jpeg).decode()
    return payload, (perf_counter() - started) * 1000


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--base-url', default='https://192.168.1.185:3443')
    parser.add_argument('--ca', type=Path, required=True)
    parser.add_argument('--dataset', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    context = ssl.create_default_context(cafile=str(args.ca))
    report = {'client_location': 'same PC as server, not laptop Wi-Fi', 'frame_size_limit': [1280, 720],
              'jpeg_quality': 85, 'warmup_frames_excluded': 5, 'target_browser_fps': 10,
              'scan': [], 'samples': []}
    with httpx.Client(base_url=args.base_url, verify=context, trust_env=False, timeout=30) as client:
        r = client.post('/api/auth/login', json={'username': os.environ['WEBCAM_TEST_USERNAME'],
                                                'password': os.environ['WEBCAM_TEST_PASSWORD']})
        r.raise_for_status()
        auth = r.json()['data']
        try:
            url = args.base_url.replace('https://', 'wss://') + '/ai/api/v1/streams/ws/webcam'
            with connect(url, ssl=context, additional_headers={'x-benchmark': '1'}) as ws:
                ws.send(auth['accessToken'])
                assert json.loads(ws.recv(timeout=15))['type'] == 'ready'
                positive = None
                for label in sorted((args.dataset / 'labels/train2017').glob('*.txt')):
                    if not any(line.split()[0] == '67' for line in label.read_text().splitlines() if line.strip()):
                        continue
                    path = args.dataset / 'images/train2017' / (label.stem + '.jpg')
                    payload, _ = prepare(path)
                    ws.send(payload)
                    result = json.loads(ws.recv(timeout=30))
                    phones = [d['confidence'] for d in result['detections'] if d['label'] == 'cell phone']
                    report['scan'].append({'image': path.name, 'phone_confidences': phones})
                    if phones and positive is None:
                        positive = path
                if positive is None:
                    raise RuntimeError('No reference image produced a phone detection')
                report['benchmark_image'] = positive.name
                report['frame_size'] = [result['frame_width'], result['frame_height']]
                for i in range(65):
                    payload, encode_ms = prepare(positive)
                    started = perf_counter()
                    ws.send(payload)
                    result = json.loads(ws.recv(timeout=30))
                    rtt = (perf_counter() - started) * 1000
                    if i >= 5:
                        report['frame_size'] = [result['frame_width'], result['frame_height']]
                        report['samples'].append({**result['timings'], 'encode_ms': encode_ms,
                            'roundtrip_ms': rtt, 'outside_server_ms': max(0, rtt - result['timings']['server_ms']),
                            'phone_count': sum(d['label'] == 'cell phone' for d in result['detections'])})
        finally:
            client.post('/api/auth/logout', headers={'Authorization': 'Bearer ' + auth['accessToken']},
                        json={'refreshToken': auth['refreshToken']})
    report['summary'] = {}
    for key in report['samples'][0]:
        values = [s[key] for s in report['samples']]
        report['summary'][key] = {'mean': round(float(np.mean(values)), 3),
                                  'median': round(float(np.median(values)), 3),
                                  'p95': round(float(np.percentile(values, 95)), 3)}
    mean = report['summary']
    cycle = max(100, mean['encode_ms']['mean'] + mean['roundtrip_ms']['mean'])
    report['estimated_browser_fps_with_adaptive_delay'] = round(1000 / cycle, 3)
    report['estimated_upload_mbps'] = round(mean['payload_bytes']['mean'] * 8 / cycle / 1000, 3)
    report['positive_frames'] = sum(s['phone_count'] > 0 for s in report['samples'])
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps({k: v for k, v in report.items() if k != 'samples'}, indent=2))


if __name__ == '__main__':
    main()
