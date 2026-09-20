# Docker Deployment Guide (Production)

The system is fully containerized using Docker Compose, orchestrating 9 independent services over 4 isolated internal networks.

## Prerequisites
- Docker Engine (v24+)
- Docker Compose plugin
- (Optional) NVIDIA Container Toolkit for GPU acceleration on the AI service.

## 1. Configuration
A default `.env` file should be present in the root directory. Review and update the secure credentials before deploying to a production server:
```bash
nano .env
```

Critical variables to secure:
- `POSTGRES_PASSWORD`
- `RABBITMQ_PASSWORD`
- `JWT_SECRET_KEY` (Must be at least 32 characters)
- `MINIO_ROOT_PASSWORD`

## 2. Launching the Stack
Execute the following command from the root directory (`C:\NCKH\AI-CAMERA-SYSTEM`):
```bash
docker compose up -d
```
The `-d` flag runs the containers in detached mode. The backend API will automatically wait until PostgreSQL and RabbitMQ are fully healthy before attempting to connect.

## 3. Verification
Verify all 9 containers are running:
```bash
docker compose ps
```
You should see:
- `acs_nginx` (Gateway)
- `acs_frontend` (React UI)
- `acs_backend` (.NET API)
- `acs_ai_service` (Python Engine)
- `acs_postgres` (Database)
- `acs_neo4j` (Graph)
- `acs_rabbitmq` (Broker)
- `acs_redis` (Cache)
- `acs_minio` (Object Storage)

## 4. Teardown
To safely stop the system without losing data:
```bash
docker compose down
```

> [!CAUTION]
> **Data Destruction**
> If you run `docker compose down -v`, Docker will destroy the persistent volumes (`postgres_data`, `minio_data`, etc.). All production data will be permanently lost.
