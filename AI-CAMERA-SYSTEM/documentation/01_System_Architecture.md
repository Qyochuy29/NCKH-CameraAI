# AI Camera Monitoring System — System Architecture

The AI Camera Monitoring System is an enterprise-grade platform designed to process RTSP streams, run AI-based object detection (YOLOv8) in real-time, and alert security operators of unauthorized mobile phone usage via a responsive React dashboard.

## High-Level Architecture Diagram

```mermaid
flowchart TD
    %% Define Components
    subgraph Edge[Edge Layer]
        C1[CCTV Camera 1]
        C2[CCTV Camera 2]
    end

    subgraph AI[AI Microservice - Python/FastAPI]
        SR[Stream Reader]
        YOLO[YOLOv8 + ByteTrack]
        EG[Event Generator]
    end

    subgraph Messaging[Message Broker]
        RMQ[(RabbitMQ)]
    end

    subgraph Backend[.NET Core Web API]
        RMC[RabbitMQ Consumer]
        API[REST API]
        SH[SignalR Hub]
    end

    subgraph Storage[Data Persistence]
        PG[(PostgreSQL)]
        N4J[(Neo4j)]
        RD[(Redis)]
        MIN[(MinIO)]
    end

    subgraph Client[Frontend Client]
        UI[React + AntD Dashboard]
    end

    %% Define Connections
    C1 -- RTSP Stream --> SR
    C2 -- RTSP Stream --> SR
    
    SR --> YOLO
    YOLO --> EG
    EG -- Publish Detection Event --> RMQ

    RMQ -- Consume Event --> RMC
    RMC -- Save Alert/Detection --> PG
    RMC -- Store Evidence Image --> MIN
    
    RMC -- Broadcast Event --> SH
    SH -- WebSocket Alert --> UI
    
    UI -- REST HTTP requests --> API
    API -- Read/Write --> PG
    API -- Read/Write Cache --> RD
    API -- Graph Queries --> N4J
```

## Component Overview

1. **AI Microservice**: Python-based engine that captures RTSP frames via OpenCV, processes them through YOLOv8 to detect Persons and Phones, applies ByteTrack for identity tracking, and evaluates business rules to emit structured events.
2. **RabbitMQ**: The central nervous system. Decouples the high-throughput AI engine from the transactional backend.
3. **.NET Backend**: Built on Clean Architecture. It ingests messages from RabbitMQ, persists them via Entity Framework Core, handles JWT authentication, exposes REST endpoints, and broadcasts real-time SignalR notifications.
4. **Data Layer**: 
   - **PostgreSQL**: Primary transactional store.
   - **Neo4j**: Graph database for behavioral analytics (e.g., correlating cameras that frequently capture the same offender).
   - **Redis**: Caching layer for fast API responses and SignalR backplane scaling.
   - **MinIO**: S3-compatible object storage for storing raw snapshot evidence.
5. **Frontend**: React 18 dashboard styled with Ant Design and Tailwind CSS. Features dynamic ECharts, real-time WebSocket popups, and secure JWT-based API interception.
