import asyncio
import base64
import statistics
import time

import cv2
import numpy as np
import websockets


async def main() -> None:
    frame = np.zeros((480, 640, 3), dtype=np.uint8)
    cv2.rectangle(frame, (180, 100), (460, 380), (255, 255, 255), -1)
    ok, encoded = cv2.imencode(".jpg", frame, [int(cv2.IMWRITE_JPEG_QUALITY), 80])
    if not ok:
        raise RuntimeError("Could not encode benchmark frame")
    payload = base64.b64encode(encoded).decode("ascii")

    async with websockets.connect(
        "ws://localhost:8000/api/v1/streams/ws/webcam",
        ping_interval=None,
        max_size=2**23,
    ) as socket:
        samples = []
        for index in range(23):
            started = time.perf_counter()
            await socket.send(payload)
            await socket.recv()
            elapsed_ms = (time.perf_counter() - started) * 1000
            print(f"{index + 1}: {elapsed_ms:.1f} ms", flush=True)
            if index >= 3:
                samples.append(elapsed_ms)

    print(
        "SUMMARY "
        f"n={len(samples)} "
        f"avg={statistics.mean(samples):.1f} ms "
        f"median={statistics.median(samples):.1f} ms "
        f"p95={np.percentile(samples, 95):.1f} ms "
        f"min={min(samples):.1f} ms "
        f"max={max(samples):.1f} ms "
        f"throughput={1000 / statistics.mean(samples):.2f} fps"
    )


if __name__ == "__main__":
    asyncio.run(main())
