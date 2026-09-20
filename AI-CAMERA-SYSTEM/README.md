# 🎯 AI-CAMERA-SYSTEM

> **Enterprise AI Camera Monitoring System** — Real-time mobile phone detection via CCTV cameras using YOLO + OpenCV, served through a microservice architecture.

---

## Architecture Overview

```
┌─────────────────────────────────────────────────────────────────┐
│                         NGINX Gateway                           │
│                      port 80 / 443 (TLS)                        │
└────────────┬───────────────────────────────────┬────────────────┘
             │                                   │
     ┌───────▼───────┐                  ┌────────▼────────┐
     │   Frontend    │                  │   Backend API   │
     │  React + TS   │                  │ ASP.NET Core 8  │
     │  Vite / SPA   │                  │  JWT + SignalR  │
     └───────────────┘                  └──┬──┬──┬────────┘
                                           │  │  │
                           ┌───────────────┘  │  └──────────────────┐
                           ▼                  ▼                     ▼
                   ┌────────────┐     ┌────────────┐       ┌──────────────┐
                   │ AI Service │     │ PostgreSQL  │       │    Neo4j     │
                   │  FastAPI   │     │  (primary   │       │  (graph DB)  │
                   │ YOLO+OpenCV│     │   store)    │       │  movements   │
                   └──────┬─────┘     └────────────┘       └──────────────┘
                          │
                   ┌──────▼─────┐     ┌────────────┐
                   │  RabbitMQ  │     │   Redis     │
                   │  (frames + │     │  (cache +   │
                   │  results)  │     │  sessions)  │
                   └────────────┘     └────────────┘
```

## Tech Stack

| Layer | Technology |
|---|---|
| Frontend | React 18, TypeScript, Vite, Zustand, TanStack Query, SignalR |
| Backend | ASP.NET Core 8, C#, EF Core, MediatR, Clean Architecture |
| AI | Python 3.11, FastAPI, Ultralytics YOLO, OpenCV |
| Primary DB | PostgreSQL 16 |
| Graph DB | Neo4j 5.18 (APOC) |
| Cache | Redis 7.2 |
| Messaging | RabbitMQ 3.13 |
| Gateway | Nginx 1.25 |
| Infrastructure | Docker, Docker Compose |

## Repository Structure

```
AI-CAMERA-SYSTEM/
├── frontend/                   # React + TypeScript SPA
│   ├── src/
│   │   ├── api/client.ts       # Axios + JWT interceptors
│   │   ├── types/index.ts      # All domain TypeScript types
│   │   ├── App.tsx             # React Router route tree
│   │   └── index.css           # Dark-mode design token system
│   ├── Dockerfile              # Multi-stage: dev → build → nginx
│   ├── package.json
│   └── vite.config.ts
│
├── backend/                    # ASP.NET Core 8 Web API (C#)
│   ├── src/
│   │   ├── API/                # Controllers, Hubs, Program.cs
│   │   ├── Application/        # CQRS, interfaces, DTOs (MediatR)
│   │   ├── Domain/             # Entities, DDD base classes
│   │   └── Infrastructure/     # EF Core, Redis, RabbitMQ, Neo4j, HTTP
│   ├── Dockerfile
│   └── AI-CAMERA-SYSTEM.sln
│
├── ai-service/                 # FastAPI + YOLO + OpenCV
│   ├── app/
│   │   ├── main.py             # FastAPI app + lifespan hooks
│   │   ├── core/               # config.py, logging.py
│   │   ├── routers/            # health, detect, stream
│   │   ├── services/           # yolo_service, opencv_service, rabbitmq_service
│   │   └── models/schemas.py   # Pydantic request/response models
│   ├── Dockerfile
│   └── requirements.txt
│
├── database/
│   ├── postgres/init/          # 01_schema.sql, 02_seed.sql
│   ├── neo4j/init/             # 01_constraints.cypher, 02_indexes.cypher
│   └── redis/redis.conf
│
├── docker/
│   ├── nginx/                  # nginx.conf (dev), nginx.prod.conf, ssl/
│   └── rabbitmq/               # rabbitmq.conf, definitions.json
│
├── documentation/
│   ├── architecture/           # ARCHITECTURE.md, NETWORK_DESIGN.md, SERVICE_COMMUNICATION.md
│   └── runbooks/               # LOCAL_SETUP.md
│
├── docker-compose.yml          # Base service definitions
├── docker-compose.override.yml # Dev: hot-reload, exposed ports
├── docker-compose.prod.yml     # Prod: resource limits, TLS, no debug ports
├── .env.example                # Environment variable template
├── Makefile                    # Developer convenience commands
└── .gitignore
```

## Quick Start

```bash
# 1. Copy and configure environment
cp .env.example .env
# Edit .env — fill in all CHANGE_ME_* values

# 2. Start all services (development)
make up

# 3. Apply database migrations
make db-migrate

# 4. Open the dashboard
open http://localhost
```

## Make Targets

| Command | Description |
|---|---|
| `make up` | Start all services (dev mode with hot-reload) |
| `make down` | Stop all services |
| `make logs` | Tail all service logs |
| `make ps` | Show service status |
| `make db-migrate` | Apply EF Core migrations |
| `make db-migration-add NAME=X` | Create a new migration |
| `make test` | Run all tests |
| `make prod-up` | Start in production mode |
| `make shell-backend` | Open shell in backend container |
| `make shell-ai` | Open shell in AI service container |

## Documentation

- [Architecture Overview](documentation/architecture/ARCHITECTURE.md)
- [Network Design](documentation/architecture/NETWORK_DESIGN.md)
- [Service Communication](documentation/architecture/SERVICE_COMMUNICATION.md)
- [Local Setup Guide](documentation/runbooks/LOCAL_SETUP.md)

---

> **Status**: Architecture scaffold complete. Business logic implementation in progress.
