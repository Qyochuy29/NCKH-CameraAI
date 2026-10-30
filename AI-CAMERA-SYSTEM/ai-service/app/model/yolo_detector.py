from ultralytics import YOLO
from structlog import get_logger
import numpy as np

log = get_logger()

class YoloDetector:
    """
    Wrapper for YOLOv8 model loading and configuration.
    """
    PERSON_CLASS = 0
    PHONE_CLASS = 67

    def __init__(self, model_path: str = "yolov8n.pt", conf_threshold: float = 0.25,
                 person_conf_threshold: float = 0.45, phone_conf_threshold: float = 0.20):
        self.model_path = model_path
        self.conf_threshold = conf_threshold
        self.person_conf_threshold = person_conf_threshold
        self.phone_conf_threshold = phone_conf_threshold
        self.model = None
        
        # COCO Classes: 0 is person, 67 is cell phone
        self.classes = [0, 67]

    def accepts(self, class_id: int, confidence: float) -> bool:
        threshold = self.phone_conf_threshold if class_id == self.PHONE_CLASS else self.person_conf_threshold
        return confidence >= threshold

    @property
    def candidate_confidence(self) -> float:
        return min(self.conf_threshold, self.person_conf_threshold, self.phone_conf_threshold)

    def load(self, device: str = 'cpu', image_size: int = 768):
        """Load the YOLO model."""
        log.info("Loading YOLO model...", model_path=self.model_path)
        self.model = YOLO(self.model_path)
        # Fuse on CPU before moving to CUDA; this also avoids GPU-side startup GEMM.
        self.model.fuse()
        self.model(np.zeros((720, 1280, 3), dtype=np.uint8),
                   device=device, imgsz=image_size, half=device.startswith('cuda'),
                   conf=self.candidate_confidence, classes=self.classes, verbose=False)
        log.info("YOLO model loaded successfully")

    def detect(self, frame):
        """Run detection on a single frame."""
        if not self.model:
            raise RuntimeError("Model not loaded. Call load() first.")
            
        results = self.model(
            source=frame,
            conf=self.candidate_confidence,
            classes=self.classes,
            verbose=False
        )
        return results[0] if results else None
