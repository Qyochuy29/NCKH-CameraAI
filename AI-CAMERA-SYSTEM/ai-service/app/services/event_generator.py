import time
import uuid
from datetime import datetime
from typing import Dict, List, Any
from structlog import get_logger

log = get_logger()

class EventGenerator:
    """
    Processes tracking results and generates events when business rules are met:
    Person detected + Phone detected + Confidence > Threshold.
    """
    def __init__(self, camera_id: str, person_conf_threshold: float = 0.45,
                 phone_conf_threshold: float = 0.20, cooldown_seconds: int = 3):
        self.camera_id = camera_id
        self.person_conf_threshold = person_conf_threshold
        self.phone_conf_threshold = phone_conf_threshold
        self.cooldown_seconds = cooldown_seconds
        self.last_alerts = {}
        # COCO mappings
        self.PERSON_CLASS = 0
        self.PHONE_CLASS = 67

    def generate_events(self, tracking_result, timestamp: float) -> List[Dict[str, Any]]:
        """
        Analyze a tracking result object and yield structured events.
        """
        events = []
        if tracking_result is None or tracking_result.boxes is None:
            return events

        boxes = tracking_result.boxes
        has_person = False
        phones = []

        # Parse detections in the frame
        for box in boxes:
            cls_id = int(box.cls[0].item())
            conf = float(box.conf[0].item())
            
            if cls_id == self.PERSON_CLASS:
                if conf < self.person_conf_threshold:
                    continue
                has_person = True
            elif cls_id == self.PHONE_CLASS:
                if conf < self.phone_conf_threshold:
                    continue
                # Store phone detections (track_id, conf, bbox)
                track_id = int(box.id[0].item()) if box.id is not None else None
                xyxy = box.xyxy[0].tolist()
                
                # Convert xyxy to width/height format for the backend
                bbox = {
                    "x": int(xyxy[0]),
                    "y": int(xyxy[1]),
                    "width": int(xyxy[2] - xyxy[0]),
                    "height": int(xyxy[3] - xyxy[1])
                }
                
                phones.append({
                    "track_id": track_id,
                    "confidence": conf,
                    "bbox": bbox
                })

        # Generate event only if BOTH person and phone are detected
        if has_person and phones:
            now = time.time()
            for phone in phones:
                track_id = phone["track_id"]
                key = f"{self.camera_id}:{track_id}:cell_phone"
                last_time = self.last_alerts.get(key, 0)

                if now - last_time < self.cooldown_seconds:
                    continue

                self.last_alerts[key] = now
                event = {
                    "event_id": str(uuid.uuid4()),
                    "camera_id": self.camera_id,
                    "object": "cell_phone",
                    "confidence": phone["confidence"],
                    "bounding_box": phone["bbox"],
                    "track_id": track_id,
                    "ai_detected_at": datetime.utcnow().isoformat() + "Z"
                }
                events.append(event)
                log.info("Event generated: Phone usage detected", 
                         camera_id=self.camera_id, conf=phone["confidence"], track_id=track_id)

        return events
