"""Measure local login and webcam latency without printing credentials."""
import asyncio
import base64
import json
import os
from time import perf_counter

import cv2
import httpx
import numpy as np
import websockets


async def main():
    async with httpx.AsyncClient(timeout=30) as client:
        for attempt in range(3):
            started = perf_counter()
            response = await client.post('http://nginx/api/auth/login', json={
                'username': os.environ['WEBCAM_TEST_USERNAME'],
                'password': os.environ['WEBCAM_TEST_PASSWORD'],
            })
            print(json.dumps({'login_attempt': attempt + 1, 'status': response.status_code,
                              'elapsed_ms': round((perf_counter() - started) * 1000)}))
            response.raise_for_status()
            auth = response.json()['data']
            try:
                if attempt == 0:
                    for path in ['/api/cameras?pageSize=12', '/api/dashboard/statistics']:
                        started = perf_counter()
                        result = await client.get('http://nginx' + path,
                            headers={'Authorization': 'Bearer ' + auth['accessToken']})
                        print(json.dumps({'path': path, 'status': result.status_code,
                                          'elapsed_ms': round((perf_counter()-started)*1000)}))
                    async with websockets.connect('ws://nginx/ai/api/v1/streams/ws/webcam') as ws:
                        await ws.send(auth['accessToken'])
                        await asyncio.wait_for(ws.recv(), 15)
                        _, jpg = cv2.imencode('.jpg', np.zeros((540, 960, 3), dtype=np.uint8))
                        for frame in range(5):
                            started = perf_counter()
                            await ws.send(base64.b64encode(jpg).decode())
                            result = json.loads(await asyncio.wait_for(ws.recv(), 30))
                            print(json.dumps({'frame': frame + 1,
                                'roundtrip_ms': round((perf_counter()-started)*1000),
                                'inference_ms': result.get('inference_ms')}))
            finally:
                await client.post('http://nginx/api/auth/logout',
                    headers={'Authorization': 'Bearer ' + auth['accessToken']},
                    json={'refreshToken': auth['refreshToken']})


if __name__ == '__main__':
    asyncio.run(main())
