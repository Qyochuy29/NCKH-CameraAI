from types import SimpleNamespace
import time

import cv2
import numpy as np
import torch
from fastapi import FastAPI
from fastapi.testclient import TestClient
from jose import jwt
import base64

from app.api.stream import router
from app.core.config import settings


def test_webcam_auth_frames_and_invalid_image():
    calls = []

    def model(frame, **kwargs):
        calls.append((frame.shape, kwargs))
        return [SimpleNamespace(boxes=[])]

    app = FastAPI()
    app.include_router(router)
    app.state.pipeline_engine = SimpleNamespace(
        detector=SimpleNamespace(model=model, conf_threshold=0.6, classes=[0, 67])
    )
    token = jwt.encode({"sub": "test", "exp": int(time.time()) + 60,
                        "iss": settings.jwt_issuer, "aud": settings.jwt_audience},
                       settings.jwt_secret_key, algorithm="HS256")
    with TestClient(app) as client:
        with client.websocket_connect('/streams/ws/webcam') as ws:
            ws.send_text('invalid-token')
            assert ws.receive()['code'] == 1008
        with client.websocket_connect('/streams/ws/webcam') as ws:
            ws.send_text(token)
            assert ws.receive_json() == {"type": "ready", "mode": "preview"}
            ws.send_text('not an image')
            assert 'error' in ws.receive_json()
            frame = np.zeros((1440, 1920, 3), dtype=np.uint8)
            _, jpg = cv2.imencode('.jpg', frame)
            for _ in range(2):
                ws.send_text('data:image/jpeg;base64,' + base64.b64encode(jpg).decode())
                result = ws.receive_json()
                assert result['detections'] == []
                assert result['frame_width'] <= settings.max_frame_width
                assert result['frame_height'] <= settings.max_frame_height
            assert len(calls) == 2
            assert calls[0][1]['classes'] == [0, 67]


def test_phone_detections_timings_and_private_metrics():
    box = SimpleNamespace(cls=torch.tensor([67]), conf=torch.tensor([0.87]),
                          xyxy=torch.tensor([[10, 20, 80, 120]]))
    app = FastAPI()
    app.include_router(router)
    class Model:
        names = {67: "cell phone"}

        def __call__(self, frame, **kwargs):
            return [SimpleNamespace(boxes=[box])]
    app.state.pipeline_engine = SimpleNamespace(detector=SimpleNamespace(
        model=Model(), conf_threshold=0.25, classes=[0, 67],
        accepts=lambda class_id, confidence: confidence >= 0.25))
    token = jwt.encode({"sub": "test", "exp": int(time.time()) + 60,
                        "iss": settings.jwt_issuer, "aud": settings.jwt_audience,
                        "http://schemas.microsoft.com/ws/2008/06/identity/claims/role": "Admin"},
                       settings.jwt_secret_key, algorithm="HS256")
    with TestClient(app) as client:
        assert client.get('/streams/webcam/metrics').status_code in (401, 403)
        with client.websocket_connect('/streams/ws/webcam', headers={'x-benchmark': '1'}) as ws:
            ws.send_text(token)
            ws.receive_json()
            _, jpg = cv2.imencode('.jpg', np.zeros((240, 320, 3), dtype=np.uint8))
            payload = base64.b64encode(jpg).decode()
            ws.send_text(payload)
            result = ws.receive_json()
            assert result['detections'][0]['label'] == 'cell phone'
            assert result['timings']['jpeg_bytes'] == len(jpg)
            assert result['timings']['payload_bytes'] == len(payload)
            assert result['timings']['server_ms'] >= result['timings']['inference_ms']
            ws.send_text('{"type":"client_metrics","frame_id":1,"encode_ms":2,"roundtrip_ms":30,"cycle_ms":132}')
            ws.send_text('{"type":"client_metrics","frame_id":1,"encode_ms":2,"roundtrip_ms":30,"cycle_ms":132}')
            ws.send_text(payload)
            assert ws.receive_json()['frame_id'] == 2
        sessions = client.get('/streams/webcam/metrics', headers={'Authorization': 'Bearer ' + token}).json()['sessions']
        assert sessions[0]['source'] == 'benchmark'
        assert sessions[0]['frames'] == sessions[0]['phone_frames'] == 2
        assert sessions[0]['active'] is False
        assert sessions[0]['max_phone_confidence'] == 0.87
        assert sessions[0]['client_window_frames'] == 1
        assert sessions[0]['client_metrics']['roundtrip_ms']['mean'] == 30


def test_https_fallback_auth_session_reuse_and_invalid_images():
    app = FastAPI()
    app.include_router(router)
    app.state.pipeline_engine = SimpleNamespace(detector=SimpleNamespace(
        model=lambda frame, **kwargs: [SimpleNamespace(boxes=[])],
        conf_threshold=0.25, classes=[0, 67]))

    def headers(subject):
        token = jwt.encode({"sub": subject, "exp": int(time.time()) + 60,
                            "iss": settings.jwt_issuer, "aud": settings.jwt_audience},
                           settings.jwt_secret_key, algorithm='HS256')
        return {'Authorization': 'Bearer ' + token, 'x-benchmark': '1'}

    _, jpeg = cv2.imencode('.jpg', np.zeros((240, 320, 3), dtype=np.uint8))
    image = base64.b64encode(jpeg).decode()
    with TestClient(app) as client:
        path = '/streams/webcam/frame'
        assert client.post(path, json={'image': image}).status_code in (401, 403)
        assert client.post(path, headers={'Authorization': 'Bearer invalid'}, json={'image': image}).status_code == 401
        assert client.post(path, headers=headers('viewer'), json={'image': 'invalid image'}).status_code == 400
        first = client.post(path, headers=headers('viewer'), json={'image': image})
        assert first.status_code == 200
        result = first.json()
        assert result['detections'] == [] and result['frame_id'] == 1
        assert result['timings']['jpeg_bytes'] == len(jpeg)
        body = {'image': image, 'session_id': result['session_id'],
                'client_metrics': {'frame_id': 1, 'encode_ms': 2, 'roundtrip_ms': 30, 'cycle_ms': 132}}
        assert client.post(path, headers=headers('other-user'), json=body).status_code == 403
        second = client.post(path, headers=headers('viewer'), json=body)
        assert second.status_code == 200
        assert second.json()['session_id'] == result['session_id']
        assert second.json()['frame_id'] == 2
        snapshot = app.state.webcam_sessions[result['session_id']].snapshot()
        assert snapshot['transport'] == 'https' and snapshot['frames'] == 2
        assert snapshot['client_window_frames'] == 1


def test_phone_is_not_dropped_when_person_is_present_and_phone_threshold_is_lower():
    from app.model.yolo_detector import YoloDetector
    calls = []
    boxes = [SimpleNamespace(cls=torch.tensor([label]), conf=torch.tensor([confidence]),
                             xyxy=torch.tensor([[10, 20, 80, 120]]))
             for label, confidence in [(0, .9), (67, .2)]]

    class Model:
        names = {0: 'person', 67: 'cell phone'}

        def __call__(self, frame, **kwargs):
            calls.append(kwargs)
            return [SimpleNamespace(boxes=boxes)]

    detector = YoloDetector('unused.pt', .25, .45, .15)
    detector.model = Model()
    app = FastAPI()
    app.include_router(router)
    app.state.pipeline_engine = SimpleNamespace(detector=detector)
    token = jwt.encode({'sub': 'viewer', 'exp': int(time.time()) + 60,
                        'iss': settings.jwt_issuer, 'aud': settings.jwt_audience},
                       settings.jwt_secret_key, algorithm='HS256')
    _, jpeg = cv2.imencode('.jpg', np.zeros((240, 320, 3), dtype=np.uint8))
    with TestClient(app) as client:
        response = client.post('/streams/webcam/frame', headers={'Authorization': 'Bearer ' + token},
                               json={'image': base64.b64encode(jpeg).decode()})
        assert response.status_code == 200
        assert {d['label'] for d in response.json()['detections']} == {'person', 'cell phone'}
        assert calls[0]['conf'] == .15
