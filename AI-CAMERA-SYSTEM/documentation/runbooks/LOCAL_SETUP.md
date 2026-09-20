# AI-CAMERA-SYSTEM — Local Development Setup

## Prerequisites

| Tool | Version | Install |
|---|---|---|
| Docker Desktop | ≥ 4.30 | https://docker.com |
| Docker Compose | v2 (bundled) | Included with Docker Desktop |
| GNU Make | any | Windows: via Chocolatey `choco install make` |
| Git | any | https://git-scm.com |

---

## Quick Start (5 minutes)

### 1. Clone the repository
```bash
git clone <repository-url>
cd AI-CAMERA-SYSTEM
```

### 2. Configure environment
```bash
cp .env.example .env
```
Edit `.env` and fill in all `CHANGE_ME_*` values:
- `JWT_SECRET_KEY` — generate with: `openssl rand -hex 32`
- `POSTGRES_PASSWORD`
- `NEO4J_PASSWORD`
- `REDIS_PASSWORD`
- `RABBITMQ_PASSWORD`

### 3. Start all services
```bash
make up
# or: docker compose -f docker-compose.yml -f docker-compose.override.yml up -d --build
```

### 4. Verify all services are healthy
```bash
make ps
# All services should show "healthy" or "running"
```

### 5. Run database migrations
```bash
make db-migrate
```

### 6. Access the services

| Service | URL |
|---|---|
| Frontend (Dashboard) | http://localhost |
| Backend Swagger UI | http://localhost/api/swagger |
| AI Service Docs | http://localhost:8000/docs |
| RabbitMQ Management | http://localhost:15672 (guest / see .env) |
| Neo4j Browser | http://localhost:7474 |
| Prometheus Metrics | http://localhost:8000/metrics |

---

## Development Workflow

### Viewing logs
```bash
make logs            # All services
make logs-backend    # Backend only
make logs-ai         # AI Service only
```

### Accessing shells
```bash
make shell-backend   # dotnet shell in backend container
make shell-ai        # Python shell in ai-service container
make shell-postgres  # psql console
make shell-redis     # redis-cli
```

### Adding an EF Core migration
```bash
make db-migration-add NAME=AddDetectionIndex
```

### Running tests
```bash
make test            # All services
make test-backend    # .NET tests only
make test-ai         # Python tests only
make test-frontend   # Vitest tests only
```

---

## YOLO Model Weights

Model weights are **not** included in the repository. They are loaded from a Docker volume.

**Option A — Auto-download (default)**
The YOLO service will auto-download `yolov8n.pt` from Ultralytics on first startup if
the weights file is not found at `YOLO_MODEL_PATH`.

**Option B — Manual placement**
```bash
mkdir -p ai-service/weights
# Copy your custom .pt file:
cp /path/to/your/model.pt ai-service/weights/yolov8n.pt
# Then update .env:
# YOLO_MODEL_PATH=/app/weights/yolov8n.pt
```

---

## Generating Self-Signed TLS Certificates (Dev)

```bash
cd docker/nginx/ssl
openssl req -x509 -nodes -days 365 -newkey rsa:2048 \
  -keyout server.key -out server.crt \
  -subj "/C=VN/ST=HCM/L=HoChiMinh/O=AI-Camera/CN=localhost"
```

---

## Troubleshooting

| Problem | Solution |
|---|---|
| `postgres` container unhealthy | Check `POSTGRES_PASSWORD` matches `.env` |
| `neo4j` container crashes | Increase Docker memory limit to ≥ 4GB |
| `ai-service` fails to load model | Ensure `YOLO_MODEL_PATH` volume is mounted correctly |
| Frontend can't reach API | Verify `VITE_API_BASE_URL` and Nginx proxy config |
| RabbitMQ connection refused | Wait 30s for RabbitMQ to fully initialise; `make logs-backend` |
| `make` not found on Windows | Install via Chocolatey: `choco install make` |

---

## Stopping the stack
```bash
make down
# or to also remove volumes (DESTRUCTIVE):
docker compose down -v
```
