from types import SimpleNamespace
import time

import cv2
import numpy as np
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
