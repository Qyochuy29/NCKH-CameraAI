from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict

class Settings(BaseSettings):
    yolo_model_path: str = "yolov8n.pt"
    yolo_confidence_threshold: float = 0.25
    person_confidence_threshold: float = 0.45
    phone_confidence_threshold: float = 0.20
    phone_confirmation_seconds: float = Field(default=2.0, gt=0, allow_inf_nan=False)
    phone_verifier_model_path: str = ""
    phone_verifier_threshold: float = Field(default=0.45, ge=0, le=1)
    inference_image_size: int = 768
    yolo_device: str = "cpu"
    frame_skip_interval: int = 2
    max_frame_width: int = 1280
    max_frame_height: int = 720
    alert_cooldown: int = 3
    
    rabbitmq_url: str = "amqp://guest:guest@localhost:5672/"
    
    # JWT — phải khớp với backend (truyền qua env var trong docker-compose)
    jwt_secret_key: str = "dev-secret-key-change-in-production-minimum-32-chars!!"
    jwt_issuer: str = "ai-camera-system"
    jwt_audience: str = "ai-camera-system-clients"

    cors_allowed_origins: str = "*"
    max_cameras: int = 10
    backend_base_url: str = "http://127.0.0.1:5000"
    ai_event_ingest_secret: str = ""
    alert_outbox_directory: str = "data/incident-outbox"

    model_config = SettingsConfigDict(env_file=".env", env_file_encoding="utf-8", extra="ignore")

settings = Settings()
