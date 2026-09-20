# AI-CAMERA-SYSTEM — System Architecture

## Overview

AI-CAMERA-SYSTEM is a production-grade, microservice-based platform for detecting
mobile phone usage through CCTV cameras using computer vision (YOLO + OpenCV).

---

## Service Inventory

| Service | Technology | Role | Internal Port |
|---|---|---|---|
| **nginx** | Nginx 1.25 | API Gateway / Reverse Proxy | 80, 443 |
| **frontend** | React 18 + TypeScript + Vite | SPA Dashboard | 3000 |
| **backend** | ASP.NET Core 8 (C#) | REST API + Business Logic + SignalR | 5000 |
| **ai-service** | Python 3.11 + FastAPI + YOLO | Computer Vision Inference | 8000 |
| **postgres** | PostgreSQL 16 | Primary relational datastore | 5432 |
| **neo4j** | Neo4j 5.18 (APOC) | Graph relationships (movement, alerts) | 7687 |
| **redis** | Redis 7.2 | Cache + Session + Pub/Sub | 6379 |
| **rabbitmq** | RabbitMQ 3.13 | Async message broker | 5672 |

---

## High-Level Data Flow

```mermaid
sequenceDiagram
    participant CAM as CCTV Camera (RTSP)
    participant BE  as Backend API
    participant MQ  as RabbitMQ
    participant AI  as AI Service
    participant PG  as PostgreSQL
    participant N4J as Neo4j
    participant RD  as Redis
    participant FE  as Frontend (SignalR)

    CAM->>BE: RTSP frame (via stream reader)
    BE->>MQ: Publish frame → camera.frames/frames.detect
    MQ->>AI: Deliver frame message
    AI->>AI: OpenCV preprocess → YOLO inference
    AI->>MQ: Publish result → ai.results/results.persist
    MQ->>BE: Deliver detection result
    BE->>PG: Persist Detection record
    BE->>N4J: Sync DetectionEvent node + relationships
    BE->>RD: Cache latest frame state
    BE->>MQ: Publish alert → alerts.fanout/alerts.notify
    BE-->>FE: Push alert via SignalR WebSocket
```

---

## Clean Architecture (Backend)

```
backend/src/
├── Domain/          Pure business entities & rules (no dependencies)
├── Application/     Use cases, CQRS commands/queries, interface contracts
├── Infrastructure/  EF Core, Redis, RabbitMQ, Neo4j, HTTP clients
└── API/             Controllers, Middleware, SignalR Hubs, DI bootstrap
```

Dependency direction: `API → Application → Domain` (Infrastructure implements Application interfaces)

---

## AI Inference Pipeline

```
RTSP Frame
    │
    ▼
OpenCVService.decode_and_preprocess()
    │  • Base64 decode
    │  • cv2.imdecode (JPEG/PNG → BGR ndarray)
    │  • Aspect-ratio resize to max 1280×720
    ▼
YoloService.detect()
    │  • YOLO predict (class filter: cell phone = COCO id 67)
    │  • Confidence threshold: 0.45
    │  • IOU threshold: 0.50
    ▼
List[BoundingBox]
    │
    ▼
RabbitMQ → ai.results/results.persist
    │
    ▼
Backend persists to PostgreSQL + Neo4j
    │
    ▼
SignalR push to connected clients
```

---

## Technology Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Graph DB | Neo4j | Model complex person → camera → location movement relationships |
| Message broker | RabbitMQ | Durable queues, DLX, prefetch for back-pressure |
| Cache | Redis | Fast session store + detection result caching + Pub/Sub |
| Backend arch | Clean Architecture | Testability, separation of concerns |
| AI framework | Ultralytics YOLO | Best-in-class mAP on COCO, ByteTrack built-in |
| Real-time | SignalR | WebSocket with automatic fallback, JWT-aware |
| Auth | JWT Bearer | Stateless, scales horizontally |
