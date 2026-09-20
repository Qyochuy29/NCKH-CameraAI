"""Local integration smoke test: real JWT, gateway WebSocket and YOLO, no webcam."""
import asyncio
import base64
import json
import os

import cv2
import httpx
import numpy as np
import websockets


async def main():
    async with httpx.AsyncClient(timeout=30) as client:
        response = await client.post('http://backend:5000/api/auth/login', json={
            'username': os.environ['WEBCAM_TEST_USERNAME'],
            'password': os.environ['WEBCAM_TEST_PASSWORD'],
        })
        response.raise_for_status()
        auth = response.json()['data']
        try:
            async with websockets.connect('ws://nginx/ai/api/v1/streams/ws/webcam') as ws:
                await ws.send(auth['accessToken'])
                assert json.loads(await asyncio.wait_for(ws.recv(), 15))['type'] == 'ready'
                _, jpg = cv2.imencode('.jpg', np.zeros((480, 640, 3), dtype=np.uint8))
                for _ in range(2):
                    await ws.send(base64.b64encode(jpg).decode())
                    result = json.loads(await asyncio.wait_for(ws.recv(), 30))
                    assert result['frame_width'] == 640
                    assert result['frame_height'] == 480
                    assert isinstance(result['detections'], list)
                    print('Real model via gateway: PASS', result)
        finally:
            response = await client.post('http://backend:5000/api/auth/logout',
                headers={'Authorization': 'Bearer ' + auth['accessToken']},
                json={'refreshToken': auth['refreshToken']})
            response.raise_for_status()


if __name__ == '__main__':
    asyncio.run(main())
