# Windows setup status

Prepared on 2026-10-31.

## Current state: running directly on Windows

The application now runs without Docker or restarting Windows:

Update: phone detection was upgraded to YOLOv8m on RTX 3060 with a separate
CUDA Python environment. See `PHONE_DETECTION_TUNING_2026-10-31.md` for measured
results, the process-local driver workaround and rollback details. The CPU
descriptions below record the initial setup baseline.

- Web: http://localhost:3000
- Backend: http://127.0.0.1:5000 (health: `/health`, Swagger: `/swagger`)
- AI: http://127.0.0.1:8000 (health: `/health`, docs: `/docs`)
- PostgreSQL 16: Windows service `ai-camera-postgresql-16`, port 5432.
- RabbitMQ 4.4.0 with Erlang OTP: port 5672, loopback only.
- MediaMTX 1.21.3: RTSP 8554, WebRTC 8889, local control API 9997.

Run `powershell -ExecutionPolicy Bypass -File .\scripts\start-native.ps1`
from the project directory to start missing application processes. PostgreSQL
runs as a Windows service; RabbitMQ is started by the script. Logs are in
`logs/native`, and RabbitMQ state is in `tmp/native/rabbit-state`.
Keep that state directory to retain broker data.

The new local database was initialized using EF migrations, with `uuid-ossp`
and `pgcrypto` extensions. Root `.env` credentials are mapped to localhost by
the launcher. The default administrator seeded by the application is
`admin` / `admin`; change the password in the application.

Verified against running processes:

- Login, authenticated profile, camera/detection/alert queries and dashboard statistics.
- Authenticated websocket through the web proxy, with real YOLO inference on
  a synthetic JPEG frame.
- RabbitMQ event ingestion into PostgreSQL, using both UTC timestamps ending
  in `Z` and timestamps without an offset. Temporary cameras and associated
  detections were removed afterward.
- AI health reports `ok`, webcam preview `ready`, broker connected.

The event consumer now normalizes incoming timestamps to UTC, copies retry
payloads before asynchronous processing, and preserves its queue on startup.
Redis is optional in the current backend and is disabled in native mode;
Neo4j and MinIO are not used by the current implementation and were not started.
No physical webcam or external RTSP camera has been tested. RTSP viewing needs
a real source registered under its camera UUID in MediaMTX; its local API is
available to configure that mapping. AI currently uses CPU.

## Docker installation snapshot

Installed on the host:

- .NET SDK 8.0.427 and project NuGet dependencies.
- Python 3.11.9; runtime and development requirements in `ai-service/.venv`.
- EF Core CLI 8.0.33 in `backend/.tools`.
- Docker Desktop, Docker CLI 29.9.2 and Compose v5.6.1.
- WSL 2.7.14 and the WSL/Virtual Machine Platform Windows features.
- Frontend dependencies using `npm ci` (448 packages).
- YOLO model at `ai-service/weights/yolov8n.pt`.

The existing Node.js 26.13.0 and npm 11.20.0 were retained. `.env` contains
generated local credentials and is excluded from Git.

Validation completed:

- Frontend production build passed.
- Backend build passed with 12 existing compiler/documentation warnings and no errors.
- `pip check` passed; the AI test suite passed (1 test).
- YOLO loaded and processed a synthetic frame on CPU.
- AI `/health` returned HTTP 200, with webcam preview ready and the broker disconnected.
- Development Compose configuration validated for all 10 services.

## Optional Docker continuation after restarting Windows

Windows reports `RestartNeeded: True` for the newly enabled virtualization
features. Docker Engine is unavailable in the current session. Container images,
container builds, database initialization and full-stack checks remain pending.

1. Save work and restart Windows.
2. Open Docker Desktop and wait for its engine to become ready.
3. From `AI-CAMERA-SYSTEM`, run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\start-local.ps1
   ```

The script builds and starts the stack, including PostgreSQL, Redis, RabbitMQ,
Neo4j, MinIO, MediaMTX and Nginx. The first run requires network access and may
take several minutes. If startup fails, inspect `docker compose ps` and
`docker compose logs`. Open `http://localhost` after successful startup.

The Python environment currently uses CPU PyTorch (`torch.cuda.is_available()`
is false), matching `YOLO_DEVICE=cpu` in `.env`. The NVIDIA driver detects the
RTX 3060; GPU inference needs a CUDA-enabled PyTorch installation and separate
validation. The base Compose file also reserves an NVIDIA GPU for the AI
container, so Docker must have WSL GPU support available even in CPU inference mode.
