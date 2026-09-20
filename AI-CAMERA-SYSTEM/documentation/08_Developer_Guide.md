# Developer Guide

Welcome to the AI Camera System engineering team. This guide outlines coding standards, contribution workflows, and system architecture.

## Monorepo Structure
```text
AI-CAMERA-SYSTEM/
├── frontend/       # React 18, Vite, AntD, Tailwind (TypeScript)
├── backend/        # ASP.NET Core 8 Web API (C#)
├── ai-service/     # FastAPI, YOLOv8, OpenCV (Python)
├── database/       # Init scripts for Postgres, Neo4j, Redis
├── docker/         # Shared Docker configs (Nginx, RabbitMQ)
└── documentation/  # Architecture diagrams and manuals
```

## Backend (.NET)
- **Architecture**: Domain-Driven Design (Clean Architecture).
- **Layers**: 
  - `Domain` (Entities, Value Objects)
  - `Application` (Interfaces, DTOs, CQRS/Services)
  - `Infrastructure` (EF Core, RabbitMQ clients, Token generation)
  - `API` (Controllers, SignalR Hubs, Middleware)
- **Rules**: 
  - Controllers must be thin. All business logic resides in `Application/Services`.
  - Do not expose Domain entities directly via API; always map to DTOs.

## Frontend (React)
- **State Management**: Use `Zustand` for global state (e.g., Auth). Use `@tanstack/react-query` for all server state (fetching, caching).
- **Styling**: Do not write raw CSS. Use Tailwind utility classes. For complex components (Tables, Modals), rely on Ant Design.
- **API Calls**: Always use the centralized `api` Axios instance in `src/services/api.ts` so JWT tokens and refresh logic are handled automatically.

## AI Service (Python)
- **Concurrency**: Use `asyncio` for all I/O (RabbitMQ publishing, API calls). However, YOLO inference is CPU/GPU blocking. Run `model.track()` inside a `run_in_executor` thread pool to prevent starving the FastAPI event loop.
- **Dependencies**: Keep `requirements.txt` strictly pinned.

## Git Workflow
- Branch naming: `feature/camera-crud`, `bugfix/memory-leak`, `hotfix/login-crash`.
- Commits: Use Conventional Commits (`feat: ...`, `fix: ...`).
