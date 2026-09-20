import asyncio
import os
from contextlib import asynccontextmanager
from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from structlog import get_logger

import torch
# PyTorch 2.6 security fix for Ultralytics YOLO loading (monkeypatch)
_original_torch_load = torch.load
def _patched_torch_load(*args, **kwargs):
    kwargs['weights_only'] = False
    return _original_torch_load(*args, **kwargs)
torch.load = _patched_torch_load

    
from app.camera.stream_reader import StreamReader
from app.model.yolo_detector import YoloDetector
from app.tracking.byte_tracker import ByteTracker
from app.services.event_generator import EventGenerator
from app.services.event_sender import EventSender
from app.api import stream
from app.core.config import settings

log = get_logger()

# ── Pipeline Engine ──────────────────────────────────────────────────────────
class PipelineEngine:
    """Manages the lifecycle of active streams and their inference loops."""
    def __init__(self):
        self.stream_readers = {}  # camera_id -> StreamReader
        self.inference_tasks = {} # camera_id -> Task
        
        # Load YOLO model once
        self.detector = YoloDetector(settings.yolo_model_path, settings.yolo_confidence_threshold)
        self.detector.load()
        self.trackers = {} # camera_id -> ByteTracker
        self.active_websockets = {} # camera_id -> set of WebSocket
        
        # RabbitMQ Event Sender
        self.event_sender = EventSender(settings.rabbitmq_url)
        self.broker_task = None

    async def start(self):
        # Webcam preview does not publish events and can run while the broker
        # is unavailable. Retry the broker independently of HTTP/WS startup.
        self.broker_task = asyncio.create_task(self._connect_broker())

    async def _connect_broker(self):
        while True:
            try:
                await self.event_sender.connect()
                return
            except Exception:
                log.warning("Event broker unavailable; webcam preview remains available")
                await asyncio.sleep(10)

    async def stop(self):
        if self.broker_task:
            self.broker_task.cancel()
            try:
                await self.broker_task
            except asyncio.CancelledError:
                pass
        # Stop all streams
        camera_ids = list(self.stream_readers.keys())
        for cid in camera_ids:
            await self.remove_stream(cid)
        await self.event_sender.close()

    async def add_stream(self, camera_id: str, rtsp_url: str) -> bool:
        if camera_id in self.stream_readers:
            return False
            
        reader = StreamReader(camera_id, rtsp_url)
        self.stream_readers[camera_id] = reader
        self.trackers[camera_id] = ByteTracker(self.detector)
        await reader.start()
        
        # Start inference background task
        task = asyncio.create_task(self._inference_loop(camera_id, reader))
        self.inference_tasks[camera_id] = task
        return True

    async def remove_stream(self, camera_id: str) -> bool:
        if camera_id not in self.stream_readers:
            return False
            
        reader = self.stream_readers.pop(camera_id)
        self.trackers.pop(camera_id, None)
        await reader.stop()
        
        task = self.inference_tasks.pop(camera_id, None)
        if task:
            task.cancel()
            try:
                await task
            except asyncio.CancelledError:
                pass
        return True

    async def _inference_loop(self, camera_id: str, reader: StreamReader):
        log.info("Inference loop started", camera_id=camera_id)
        generator = EventGenerator(
            camera_id,
            settings.person_confidence_threshold,
            settings.phone_confidence_threshold,
            settings.alert_cooldown,
        )
        
        import json
        
        try:
            while reader.running:
                # Wait for next frame
                frame, timestamp = await reader.get_frame()
                
                # Run ByteTrack (which calls YOLO inference under the hood)
                # Note: Ultralytics track() is blocking. In a high-FPS production system, 
                # this should be pushed to a ProcessPoolExecutor to avoid blocking the asyncio event loop.
                # For simplicity and YOLO's internal optimizations, we call it directly here.
                loop = asyncio.get_running_loop()
                tracker = self.trackers[camera_id]
                tracking_result = await loop.run_in_executor(
                    None, tracker.track, frame, settings.inference_image_size, settings.yolo_device
                )
                
                # Generate business events
                events = generator.generate_events(tracking_result, timestamp)
                
                # Publish events
                from datetime import datetime
                for event in events:
                    event["rabbit_published_at"] = datetime.utcnow().isoformat() + "Z"
                    await self.event_sender.send_event(event)
                    
                # Broadcast real-time detections to connected WebSockets
                if camera_id in self.active_websockets and self.active_websockets[camera_id]:
                    # Parse detections for frontend
                    detections = []
                    if tracking_result and tracking_result.boxes:
                        for box in tracking_result.boxes:
                            b = box.xyxy[0].cpu().numpy().tolist()
                            conf = float(box.conf[0].cpu().numpy())
                            cls_id = int(box.cls[0].cpu().numpy())
                            if not self.detector.accepts(cls_id, conf):
                                continue
                            label = self.detector.model.names[cls_id]
                            detections.append({
                                "bbox": b,
                                "confidence": conf,
                                "label": label
                            })
                    
                    if detections:
                        payload = {"detections": detections, "fps": 25} # Static fps for now, or calculate real fps
                        disconnected = set()
                        for ws in self.active_websockets[camera_id]:
                            try:
                                await ws.send_json(payload)
                            except Exception:
                                disconnected.add(ws)
                        for ws in disconnected:
                            self.active_websockets[camera_id].remove(ws)
                    
        except asyncio.CancelledError:
            log.info("Inference loop cancelled", camera_id=camera_id)
        except Exception as e:
            log.error("Error in inference loop", camera_id=camera_id, error=str(e))


# ── FastAPI App Setup ────────────────────────────────────────────────────────
engine = PipelineEngine()

@asynccontextmanager
async def lifespan(app: FastAPI):
    log.info("Starting AI Detection Microservice...",
             model=settings.yolo_model_path,
             device=settings.yolo_device,
             conf=settings.yolo_confidence_threshold,
             frame_skip=settings.frame_skip_interval)
    await engine.start()
    app.state.pipeline_engine = engine
    yield
    log.info("Shutting down AI Detection Microservice...")
    await engine.stop()

app = FastAPI(title="AI Detection Microservice", lifespan=lifespan)

app.add_middleware(
    CORSMiddleware,
    allow_origins=settings.cors_allowed_origins.split(",") if settings.cors_allowed_origins else ["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(stream.router, prefix="/api/v1")

@app.get("/health")
async def health_check():
    broker_connected = bool(engine.event_sender.connection and not engine.event_sender.connection.is_closed)
    return {"status": "ok" if broker_connected else "degraded", "webcam_preview": "ready",
            "event_broker_connected": broker_connected, "active_streams": len(engine.stream_readers)}
