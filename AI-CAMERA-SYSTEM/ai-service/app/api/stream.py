from pydantic import BaseModel, HttpUrl
from fastapi import APIRouter, HTTPException, BackgroundTasks, Request, WebSocket, WebSocketDisconnect, Depends, Header
from fastapi.security import HTTPBearer, HTTPAuthorizationCredentials
from structlog import get_logger
import cv2
import numpy as np
import base64
import json
import time
import datetime
import asyncio
import torch
from jose import jwt, JWTError

log = get_logger()
router = APIRouter(prefix="/streams", tags=["streams"])

from app.core.config import settings

security = HTTPBearer()

def verify_token(credentials: HTTPAuthorizationCredentials = Depends(security)):
    try:
        payload = jwt.decode(
            credentials.credentials, 
            settings.jwt_secret_key, 
            algorithms=["HS256"], 
            audience=settings.jwt_audience, 
            issuer=settings.jwt_issuer
        )
        role = payload.get("http://schemas.microsoft.com/ws/2008/06/identity/claims/role")
        if role not in ["Admin", "Manager"]:
            raise HTTPException(status_code=403, detail="Insufficient permissions")
        return payload
    except JWTError as e:
        log.error("JWT verification failed", error=str(e))
        raise HTTPException(status_code=401, detail="Invalid token")

class StartStreamRequest(BaseModel):
    camera_id: str
    rtsp_url: str

class StopStreamRequest(BaseModel):
    camera_id: str

class ValidateRtspRequest(BaseModel):
    rtsp_url: str

class SettingsUpdateRequest(BaseModel):
    yolo_confidence_threshold: float = None
    frame_skip_interval: int = None
    alert_cooldown: int = None
    max_frame_width: int = None
    max_frame_height: int = None

@router.put("/settings")
async def update_settings(request: SettingsUpdateRequest, req: Request):
    """
    Hot-reload configuration for the AI Service.
    """
    if request.yolo_confidence_threshold is not None:
        settings.yolo_confidence_threshold = request.yolo_confidence_threshold
        # Also update the running detector instance
        engine = req.app.state.pipeline_engine
        if hasattr(engine, 'detector'):
            engine.detector.conf_threshold = request.yolo_confidence_threshold
            
    if request.frame_skip_interval is not None:
        settings.frame_skip_interval = request.frame_skip_interval
        
    if request.alert_cooldown is not None:
        settings.alert_cooldown = request.alert_cooldown
        
    if request.max_frame_width is not None:
        settings.max_frame_width = request.max_frame_width
        
    if request.max_frame_height is not None:
        settings.max_frame_height = request.max_frame_height
        
    return {"status": "success", "message": "Settings updated"}

@router.post("/validate-rtsp")
async def validate_rtsp(request: ValidateRtspRequest):
    """
    Validate if an RTSP URL is accessible using OpenCV.
    """
    try:
        # Use a background thread so we don't block the async loop
        def check_rtsp():
            cap = cv2.VideoCapture(request.rtsp_url)
            # Set a 3 second timeout for connection if possible, though OpenCV VideoCapture timeout is tricky
            cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
            is_opened = cap.isOpened()
            if is_opened:
                ret, _ = cap.read()
                cap.release()
                return ret
            return False

        success = await asyncio.to_thread(check_rtsp)
        if success:
            return {"status": "success", "message": "RTSP stream is accessible"}
        else:
            raise HTTPException(status_code=400, detail="Cannot connect to RTSP stream or read frames.")
    except Exception as e:
        log.error("Error validating RTSP", url=request.rtsp_url, error=str(e))
        raise HTTPException(status_code=400, detail=f"Cannot connect to RTSP stream: {str(e)}")

@router.post("/start")
async def start_stream(request: StartStreamRequest, req: Request, _ = Depends(verify_token)):
    """
    Register and start an RTSP stream processing pipeline for a camera.
    """
    engine = req.app.state.pipeline_engine
    if not engine.event_sender.exchange:
        raise HTTPException(status_code=503, detail="Event broker unavailable; only webcam preview is ready.")
    
    if len(engine.stream_readers) >= settings.max_cameras:
        raise HTTPException(status_code=400, detail=f"Maximum number of cameras ({settings.max_cameras}) reached.")
        
    success = await engine.add_stream(request.camera_id, request.rtsp_url)
    
    if not success:
        raise HTTPException(status_code=400, detail=f"Stream for camera {request.camera_id} is already running.")
    
    return {"status": "started", "camera_id": request.camera_id}

@router.post("/stop")
async def stop_stream(request: StopStreamRequest, req: Request, _ = Depends(verify_token)):
    """
    Stop an RTSP stream processing pipeline for a camera.
    """
    engine = req.app.state.pipeline_engine
    success = await engine.remove_stream(request.camera_id)
    
    if not success:
        raise HTTPException(status_code=404, detail=f"Stream for camera {request.camera_id} is not running.")
    
    return {"status": "stopped", "camera_id": request.camera_id}

@router.get("/")
async def list_streams(req: Request):
    """
    List all currently running stream pipelines.
    """
    engine = req.app.state.pipeline_engine
    active_cameras = list(engine.stream_readers.keys())
    return {"active_streams": active_cameras}

@router.websocket("/ws/webcam")
async def webcam_endpoint(websocket: WebSocket):
    """Authenticated, inference-only webcam preview; no synthetic DB events."""
    await websocket.accept()
    try:
        token = await asyncio.wait_for(websocket.receive_text(), timeout=10)
        jwt.decode(token, settings.jwt_secret_key, algorithms=["HS256"],
                   audience=settings.jwt_audience, issuer=settings.jwt_issuer)
    except (JWTError, asyncio.TimeoutError):
        await websocket.close(code=1008, reason="Invalid or missing token")
        return
    except WebSocketDisconnect:
        return

    detector = websocket.app.state.pipeline_engine.detector
    if not hasattr(websocket.app.state, "webcam_inference_lock"):
        websocket.app.state.webcam_inference_lock = asyncio.Lock()
    lock = websocket.app.state.webcam_inference_lock
    await websocket.send_json({"type": "ready", "mode": "preview"})
    try:
        while True:
            data = await websocket.receive_text()
            if len(data) > 3_000_000:
                await websocket.send_json({"error": "Ảnh webcam quá lớn."})
                continue
            try:
                encoded = data.split(",", 1)[-1]
                raw = base64.b64decode(encoded, validate=True)
                frame = cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_COLOR)
                if frame is None:
                    raise ValueError("Invalid JPEG")
            except (ValueError, cv2.error):
                await websocket.send_json({"error": "Không đọc được ảnh webcam."})
                continue
            h, w = frame.shape[:2]
            scale = min(1.0, settings.max_frame_width / w, settings.max_frame_height / h)
            if scale < 1:
                frame = cv2.resize(frame, (max(1, int(w * scale)), max(1, int(h * scale))))
            h, w = frame.shape[:2]
            started = time.perf_counter()
            async with lock:
                results = await asyncio.to_thread(
                    detector.model, frame, conf=detector.conf_threshold,
                    classes=detector.classes, verbose=False, half=False,
                    device=settings.yolo_device, imgsz=settings.inference_image_size,
                )
            detections = []
            if results:
                for box in results[0].boxes:
                    class_id = int(box.cls[0].item())
                    confidence = float(box.conf[0].item())
                    if not detector.accepts(class_id, confidence):
                        continue
                    detections.append({
                        "bbox": box.xyxy[0].cpu().numpy().tolist(),
                        "confidence": confidence,
                        "label": detector.model.names[class_id],
                    })
            await websocket.send_json({
                "detections": detections, "frame_width": w, "frame_height": h,
                "inference_ms": round((time.perf_counter() - started) * 1000),
            })
    except WebSocketDisconnect:
        log.info("Webcam preview disconnected")
    except Exception:
        log.exception("Webcam inference failed")
        await websocket.close(code=1011, reason="Inference failed")

@router.websocket("/ws/stream/{camera_id}")
async def stream_endpoint(websocket: WebSocket, camera_id: str):
    await websocket.accept()
    engine = websocket.app.state.pipeline_engine
    
    if camera_id not in engine.active_websockets:
        engine.active_websockets[camera_id] = set()
    engine.active_websockets[camera_id].add(websocket)
    
    try:
        while True:
            await websocket.receive_text()
    except WebSocketDisconnect:
        engine.active_websockets[camera_id].remove(websocket)
        if not engine.active_websockets[camera_id]:
            del engine.active_websockets[camera_id]
