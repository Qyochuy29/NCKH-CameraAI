"""Small labelled reference comparison; not a real-world accuracy estimate."""
import argparse
import json
from pathlib import Path
from time import perf_counter

import cv2
import numpy as np
from app.core.cuda_driver import prepare_cuda_driver
prepare_cuda_driver()
import torch
from ultralytics import YOLO


def iou(a, b):
    area = max(0, min(a[2], b[2]) - max(a[0], b[0])) * max(0, min(a[3], b[3]) - max(a[1], b[1]))
    union = (a[2]-a[0])*(a[3]-a[1]) + (b[2]-b[0])*(b[3]-b[1]) - area
    return area / union if union else 0


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--device', default='cuda:0')
    p.add_argument('--output', type=Path, required=True)
    p.add_argument('--models', nargs='+', default=['yolov8n.pt', 'yolov8s.pt', 'yolov8m.pt'])
    p.add_argument('--sizes', nargs='+', type=int, default=[768, 960])
    p.add_argument('--roi', action='store_true')
    p.add_argument('--phone-threshold', type=float, default=.20)
    args = p.parse_args()
    root = Path(__file__).resolve().parent.parent
    dataset = root / 'tmp/ai-benchmark/coco128'
    labels = sorted((dataset / 'labels/train2017').glob('*.txt'))
    positive = [f for f in labels if any(l.startswith('67 ') for l in f.read_text().splitlines())]
    negative = [f for f in labels if f not in positive][::5][:25]
    frames = []
    for label in positive + negative:
        frame = cv2.imread(str(dataset / 'images/train2017' / (label.stem + '.jpg')))
        h, w = frame.shape[:2]
        scale = min(1, 1280/w, 720/h)
        frame = cv2.resize(frame, (round(w*scale), round(h*scale)))
        _, jpg = cv2.imencode('.jpg', frame, [cv2.IMWRITE_JPEG_QUALITY, 85])
        frame = cv2.imdecode(jpg, cv2.IMREAD_COLOR)
        h, w = frame.shape[:2]
        truth = []
        for line in label.read_text().splitlines():
            fields = line.split()
            if fields[0] != '67': continue
            x, y, bw, bh = map(float, fields[1:])
            truth.append([(x-bw/2)*w, (y-bh/2)*h, (x+bw/2)*w, (y+bh/2)*h])
        frames.append((label.stem, frame, truth))
    # These files are downloaded from the official model release.
    original_load = torch.load
    torch.load = lambda *a, **kw: original_load(*a, **{**kw, 'weights_only': False})
    rows = []
    for name in args.models:
        for size in args.sizes:
            model = YOLO(str(root / 'ai-service/weights' / name))
            model.fuse()
            options = dict(device=args.device, half=args.device != 'cpu', imgsz=size,
                           conf=args.phone_threshold, classes=[0, 67], verbose=False)
            for _ in range(3): model(frames[0][1], **options)
            timings, tp, fp, fn, hits = [], 0, 0, 0, []
            for stem, frame, truth in frames:
                if args.device != 'cpu': torch.cuda.synchronize()
                started = perf_counter()
                result = model(frame, **options)[0]
                predictions = [(b.xyxy[0].cpu().tolist(), float(b.conf[0])) for b in result.boxes if int(b.cls[0]) == 67]
                if args.roi:
                    people = [b.xyxy[0].cpu().tolist() for b in result.boxes if int(b.cls[0]) == 0 and float(b.conf[0]) >= .35]
                    people.sort(key=lambda b:(b[2]-b[0])*(b[3]-b[1]),reverse=True)
                    crops, offsets = [], []
                    for b in people[:2]:
                        dx,dy=(b[2]-b[0])*.15,(b[3]-b[1])*.15
                        x1,y1=max(0,int(b[0]-dx)),max(0,int(b[1]-dy))
                        x2,y2=min(frame.shape[1],int(b[2]+dx)),min(frame.shape[0],int(b[3]+dy))
                        if x2-x1>=32 and y2-y1>=32:
                            crops.append(frame[y1:y2,x1:x2]);offsets.append((x1,y1))
                    if crops:
                        crop_results=model(crops,**{**options,'imgsz':640,'classes':[67]})
                        for crop_result,(x,y) in zip(crop_results,offsets):
                            for b in crop_result.boxes:
                                box=b.xyxy[0].cpu().tolist()
                                predictions.append(([box[0]+x,box[1]+y,box[2]+x,box[3]+y],float(b.conf[0])))
                        merged=[]
                        for box,confidence in sorted(predictions,key=lambda item:item[1],reverse=True):
                            if not any(iou(box,prior[0])>.45 for prior in merged): merged.append((box,confidence))
                        predictions=merged
                if args.device != 'cpu': torch.cuda.synchronize()
                timings.append((perf_counter()-started)*1000)
                remaining = set(range(len(truth)))
                image_tp = 0
                for box, confidence in sorted(predictions, key=lambda x:x[1], reverse=True):
                    match = max(remaining, key=lambda i:iou(box,truth[i]), default=None)
                    if match is not None and iou(box,truth[match]) >= .5:
                        tp += 1; image_tp += 1; remaining.remove(match)
                    else: fp += 1
                fn += len(remaining)
                if truth: hits.append({'image': stem, 'gt': len(truth), 'matched': image_tp,
                                       'confidences': [round(c,3) for _,c in predictions]})
            row = dict(model=name,imgsz=size,device=args.device,roi=args.roi,phone_threshold=args.phone_threshold,images=len(frames),
                       true_positives=tp,false_positives=fp,false_negatives=fn,
                       mean_ms=round(float(np.mean(timings)),2),p95_ms=round(float(np.percentile(timings,95)),2),
                       positive_images=hits)
            rows.append(row); print(json.dumps(row),flush=True)
            del model
            if args.device != 'cpu': torch.cuda.empty_cache()
    args.output.write_text(json.dumps(rows,indent=2),encoding='utf-8')


if __name__ == '__main__': main()
