"""Shared inference for websocket and HTTPS webcam frames."""
import asyncio
import base64
from time import perf_counter

import cv2
import numpy as np

from app.core.config import settings


async def infer_webcam_frame(app, data):
    started = perf_counter()
    if len(data) > 3_000_000:
        raise ValueError("Ảnh webcam quá lớn.")
    try:
        raw = base64.b64decode(data.split(',', 1)[-1], validate=True)
        frame = cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_COLOR)
        if frame is None:
            raise ValueError("Invalid image")
    except (ValueError, cv2.error) as exc:
        raise ValueError("Không đọc được ảnh webcam.") from exc
    h, w = frame.shape[:2]
    scale = min(1.0, settings.max_frame_width / w, settings.max_frame_height / h)
    if scale < 1:
        frame = cv2.resize(frame, (max(1, int(w * scale)), max(1, int(h * scale))))
    h, w = frame.shape[:2]
    decoded = perf_counter()
    if not hasattr(app.state, 'webcam_inference_lock'):
        app.state.webcam_inference_lock = asyncio.Lock()
    detector = app.state.pipeline_engine.detector
    async with app.state.webcam_inference_lock:
        inference_started = perf_counter()
        results = await asyncio.to_thread(
            detector.model, frame, conf=getattr(detector, 'candidate_confidence', detector.conf_threshold), classes=detector.classes,
            verbose=False, half=settings.yolo_device.startswith('cuda'), device=settings.yolo_device, imgsz=settings.inference_image_size)
        inference_finished = perf_counter()
    detections = []
    if results:
        for box in results[0].boxes:
            class_id, confidence = int(box.cls[0].item()), float(box.conf[0].item())
            if detector.accepts(class_id, confidence):
                detections.append({'bbox': box.xyxy[0].cpu().numpy().tolist(),
                                   'confidence': confidence, 'label': detector.model.names[class_id]})
    finished = perf_counter()
    timings = {'decode_ms': round((decoded - started) * 1000, 3),
               'queue_ms': round((inference_started - decoded) * 1000, 3),
               'inference_ms': round((inference_finished - inference_started) * 1000, 3),
               'postprocess_ms': round((finished - inference_finished) * 1000, 3),
               'server_ms': round((finished - started) * 1000, 3),
               'jpeg_bytes': len(raw), 'payload_bytes': len(data.encode('utf-8'))}
    return {'detections': detections, 'frame_width': w, 'frame_height': h,
            'inference_ms': timings['inference_ms'], 'timings': timings}
