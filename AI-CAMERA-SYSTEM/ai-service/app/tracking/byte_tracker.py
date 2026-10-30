from structlog import get_logger

log = get_logger()

class ByteTracker:
    """
    Wrapper for Ultralytics' built-in ByteTrack.
    Uses the YOLO model's `track` method to maintain object identities.
    """
    def __init__(self, model_wrapper, tracker_config: str = "bytetrack.yaml"):
        """
        :param model_wrapper: Instance of YoloDetector
        :param tracker_config: Tracking configuration file (built into Ultralytics)
        """
        self.model_wrapper = model_wrapper
        self.tracker_config = tracker_config
        self.persisted = True

    def track(self, frame, image_size: int = 768, device: str = "cpu"):
        """
        Run detection and tracking on a single frame.
        """
        if not self.model_wrapper.model:
            raise RuntimeError("YOLO model not loaded.")
            
        results = self.model_wrapper.model.track(
            source=frame,
            conf=self.model_wrapper.candidate_confidence,
            classes=self.model_wrapper.classes,
            tracker=self.tracker_config,
            imgsz=image_size,
            device=device,
            persist=self.persisted,
            verbose=False
        )
        
        return results[0] if results else None
