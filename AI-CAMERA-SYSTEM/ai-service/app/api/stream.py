from pydantic import BaseModel, HttpUrl, Field
from uuid import UUID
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
import httpx
import torch
from jose import jwt, JWTError

log = get_logger()
router = APIRouter(prefix="/streams", tags=["streams"])

from app.core.config import settings
from app.services.webcam_metrics import WebcamMetrics
from app.services.webcam_inference import infer_webcam_frame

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
    camera_id: UUID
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
async def start_stream(request: StartStreamRequest, req: Request, credentials: HTTPAuthorizationCredentials = Depends(security), payload = Depends(verify_token)):
    """
    Register and start an RTSP stream processing pipeline for a camera.
    """
    engine = req.app.state.pipeline_engine
    if engine.incidents.enabled:
        await bind_incident_source(req.app, request.camera_id, credentials.credentials, payload.get('sub', ''), webcam=False)
    elif not engine.event_sender.exchange:
        raise HTTPException(status_code=503, detail="Event broker unavailable; only webcam preview is ready.")
    
    if len(engine.stream_readers) >= settings.max_cameras:
        raise HTTPException(status_code=400, detail=f"Maximum number of cameras ({settings.max_cameras}) reached.")
        
    success = await engine.add_stream(str(request.camera_id), request.rtsp_url)
    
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

@router.get("/webcam/metrics")
async def webcam_metrics(req: Request, _claims=Depends(verify_token)):
    sessions = getattr(req.app.state, "webcam_sessions", {})
    return {"sessions": [session.snapshot() for session in sessions.values()]}


class WebcamFrameRequest(BaseModel):
    image: str = Field(min_length=1, max_length=3_000_000)
    session_id: UUID | None = None
    client_metrics: dict | None = None
    source_id: UUID | None = None


async def bind_incident_source(app, source_id, token, subject, webcam=True):
    incidents = getattr(app.state, 'phone_incidents', None)
    if incidents is None:
        raise HTTPException(status_code=503, detail='Dịch vụ lưu cảnh báo chưa sẵn sàng.')
    try:
        await incidents.bind(source_id, token, subject, webcam=webcam)
    except httpx.HTTPStatusError as exc:
        code = 403 if exc.response.status_code in (401, 403, 404) else 503
        raise HTTPException(status_code=code, detail='Không xác minh được nguồn camera. Hãy kết nối lại webcam.')
    except (httpx.RequestError, ValueError):
        raise HTTPException(status_code=503, detail='Chưa kết nối được dịch vụ lưu cảnh báo.')


async def observe_phone_incident(app, source_id, data, result):
    try:
        return await app.state.phone_incidents.observe(source_id, data, result)
    except (OSError, ValueError) as exc:
        log.error('Cannot save phone incident', error_type=type(exc).__name__)
        return {'state': 'unavailable', 'message': 'Chưa lưu được cảnh báo; kiểm tra nơi lưu ảnh.'}


def verify_preview_token(credentials: HTTPAuthorizationCredentials = Depends(security)):
    try:
        return jwt.decode(credentials.credentials, settings.jwt_secret_key, algorithms=["HS256"],
                          audience=settings.jwt_audience, issuer=settings.jwt_issuer)
    except JWTError:
        raise HTTPException(status_code=401, detail="Invalid token")


@router.post("/webcam/frame")
async def webcam_frame(body: WebcamFrameRequest, req: Request, claims=Depends(verify_preview_token)):
    if not hasattr(req.app.state, "webcam_sessions"):
        req.app.state.webcam_sessions = {}
    sessions = req.app.state.webcam_sessions
    owner = claims.get("sub") or claims.get("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")
    if not owner:
        raise HTTPException(status_code=401, detail="Token subject missing")
    source_id = body.source_id if req.headers.get('x-benchmark') != '1' else None
    if source_id:
        await bind_incident_source(req.app, source_id, req.headers.get('authorization', '').partition(' ')[2], owner)
    metrics = sessions.get(str(body.session_id)) if body.session_id else None
    if metrics and (getattr(metrics, "owner", None) != owner or getattr(metrics, "transport", None) != "https"):
        raise HTTPException(status_code=403, detail="Invalid preview session")
    if metrics and getattr(metrics, 'source_id', None) != source_id:
        raise HTTPException(status_code=403, detail='Preview source changed')
    if metrics is None:
        while len(sessions) >= 20:
            completed = next((key for key, value in sessions.items() if not value.active), None)
            if completed is None:
                raise HTTPException(status_code=503, detail="Too many webcam sessions")
            del sessions[completed]
        metrics = WebcamMetrics("benchmark" if req.headers.get("x-benchmark") == "1" else "webcam")
        metrics.owner, metrics.transport = owner, "https"
        metrics.source_id = source_id
        sessions[metrics.id] = metrics
    if body.client_metrics:
        metrics.record_client(body.client_metrics)
    metrics.active, metrics.finished = True, None
    try:
        result = await infer_webcam_frame(req.app, body.image)
        if source_id:
            result['incident'] = await observe_phone_incident(req.app, source_id, body.image, result)
        metrics.record(result["timings"], result["detections"])
        return {**result, "session_id": metrics.id, "frame_id": metrics.frames}
    except ValueError as exc:
        raise HTTPException(status_code=400, detail=str(exc))
    finally:
        metrics.close()


@router.websocket("/ws/webcam")
async def webcam_endpoint(websocket: WebSocket):
    """Authenticated webcam; a verified source opts in to confirmed alerts."""
    await websocket.accept()
    try:
        token = await asyncio.wait_for(websocket.receive_text(), timeout=10)
        claims = jwt.decode(token, settings.jwt_secret_key, algorithms=["HS256"],
                   audience=settings.jwt_audience, issuer=settings.jwt_issuer)
    except (JWTError, asyncio.TimeoutError):
        await websocket.close(code=1008, reason="Invalid or missing token")
        return
    except WebSocketDisconnect:
        return

    source_id = websocket.query_params.get('source_id') if websocket.headers.get('x-benchmark') != '1' else None
    if source_id:
        try:
            source_id = UUID(source_id)
            owner = claims.get('sub') or claims.get('http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier')
            if not owner:
                raise ValueError('Missing subject')
            await bind_incident_source(websocket.app, source_id, token, owner)
        except (ValueError, HTTPException):
            await websocket.close(code=1008, reason='Không xác minh được nguồn webcam; hãy kết nối lại.')
            return

    if not hasattr(websocket.app.state, "webcam_sessions"):
        websocket.app.state.webcam_sessions = {}
    sessions = websocket.app.state.webcam_sessions
    while len(sessions) >= 20:
        completed = next((key for key, value in sessions.items() if not value.active), None)
        if completed is None:
            await websocket.close(code=1013, reason="Too many webcam sessions")
            return
        del sessions[completed]
    metrics = WebcamMetrics("benchmark" if websocket.headers.get("x-benchmark") == "1" else "webcam")
    sessions[metrics.id] = metrics
    await websocket.send_json({"type": "ready", "mode": "preview"})
    try:
        while True:
            data = await websocket.receive_text()
            if data.startswith('{"type":"client_metrics",'):
                try:
                    metrics.record_client(json.loads(data))
                except (ValueError, TypeError):
                    pass
                continue
            try:
                result = await infer_webcam_frame(websocket.app, data)
            except ValueError as exc:
                await websocket.send_json({"error": str(exc)})
                continue
            metrics.record(result["timings"], result["detections"])
            if source_id:
                result['incident'] = await observe_phone_incident(websocket.app, source_id, data, result)
            await websocket.send_json({**result, "frame_id": metrics.frames})
    except WebSocketDisconnect:
        log.info("Webcam preview disconnected")
    except Exception as exc:
        log.error("Webcam inference failed", error_type=type(exc).__name__)
        await websocket.close(code=1011, reason="Inference failed")
    finally:
        metrics.close()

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
