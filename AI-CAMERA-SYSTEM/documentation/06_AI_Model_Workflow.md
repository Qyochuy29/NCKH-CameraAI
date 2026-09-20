# AI Model Workflow

The Python-based AI microservice (`ai-service`) executes a strict asynchronous processing pipeline to guarantee high-throughput, low-latency object tracking.

## Pipeline Stages

### 1. RTSP Ingestion (`app/camera/stream_reader.py`)
OpenCV establishes an RTSP connection to the camera. It continuously reads frames in a background `asyncio` task and pushes them to a synchronized queue.
- **Backpressure Mechanism**: If the queue hits maximum capacity (meaning the AI inference is lagging behind real-time), the reader drops the oldest frame. This prevents memory leaks and ensures that when the AI is ready, it receives the most recent live frame, preventing compounded latency.

### 2. YOLOv8 Inference (`app/model/yolo_detector.py`)
The frame is passed to the Ultralytics YOLOv8 engine.
- To optimize compute, the engine is strictly limited to two COCO classes:
  - Class `0`: Person
  - Class `67`: Cell Phone
- By ignoring cars, animals, and furniture, inference time is drastically reduced.

### 3. Identity Tracking (`app/tracking/byte_tracker.py`)
The system leverages YOLO's built-in ByteTrack integration (`tracker="bytetrack.yaml"`).
- This ensures that a person detected in Frame 1 is identified as the exact same person in Frame 2.
- This prevents the system from generating 30 alerts per second for the same incident.

### 4. Event Generation (`app/services/event_generator.py`)
The business rules engine evaluates the tracked bounding boxes.
- **Rule**: An event is ONLY yielded if the frame contains a Person AND a Cell Phone, and the confidence score exceeds the configured threshold (default 60%).

### 5. Message Publishing (`app/services/event_sender.py`)
The generated JSON payload is asynchronously published to RabbitMQ (`ai.results` exchange) using `aio-pika`.
