import asyncio
import cv2
import time
from typing import Optional
from structlog import get_logger
from app.core.config import settings

log = get_logger()

def resize_frame(frame, max_width, max_height):
    h, w = frame.shape[:2]
    if w <= max_width and h <= max_height:
        return frame
    
    scale = min(max_width/w, max_height/h)
    new_w = int(w * scale)
    new_h = int(h * scale)
    return cv2.resize(frame, (new_w, new_h))

class StreamReader:
    """
    Reads an RTSP stream continuously and pushes frames to an async queue.
    """
    def __init__(self, camera_id: str, rtsp_url: str, queue_size: int = 30):
        self.camera_id = camera_id
        self.rtsp_url = rtsp_url
        self.frame_queue = asyncio.Queue(maxsize=queue_size)
        self.running = False
        self._task: Optional[asyncio.Task] = None

    async def start(self):
        if self.running:
            return
        self.running = True
        self._task = asyncio.create_task(self._read_loop())
        log.info("StreamReader started", camera_id=self.camera_id, rtsp_url=self.rtsp_url)

    async def stop(self):
        self.running = False
        if self._task:
            await self._task
            self._task = None
        log.info("StreamReader stopped", camera_id=self.camera_id)

    async def get_frame(self):
        """Get the next frame from the queue."""
        return await self.frame_queue.get()

    async def _read_loop(self):
        cap = None
        frame_index = 0
        while self.running:
            try:
                if cap is None or not cap.isOpened():
                    log.info("Connecting to RTSP stream...", camera_id=self.camera_id)
                    cap = cv2.VideoCapture(self.rtsp_url)
                    
                    # Connection failed
                    if not cap.isOpened():
                        log.warning("Failed to open stream, retrying in 5s...", camera_id=self.camera_id)
                        await asyncio.sleep(5)
                        continue

                ret, frame = cap.read()
                
                if not ret:
                    log.warning("Stream disconnected, attempting to reconnect...", camera_id=self.camera_id)
                    cap.release()
                    cap = None
                    await asyncio.sleep(2)
                    continue

                frame_index += 1
                if frame_index % settings.frame_skip_interval != 0:
                    continue

                frame = resize_frame(frame, settings.max_frame_width, settings.max_frame_height)

                # If queue is full, drop the oldest frame to keep up with live stream
                if self.frame_queue.full():
                    try:
                        self.frame_queue.get_nowait()
                        self.frame_queue.task_done()
                    except asyncio.QueueEmpty:
                        pass
                
                # Add frame and timestamp to queue
                timestamp = time.time()
                await self.frame_queue.put((frame, timestamp))
                
                # Small sleep to yield control to the event loop
                await asyncio.sleep(0.001)

            except Exception as e:
                log.error("Error reading stream", camera_id=self.camera_id, error=str(e))
                await asyncio.sleep(5)
                if cap:
                    cap.release()
                    cap = None

        if cap:
            cap.release()
