# AI-CAMERA-SYSTEM — Service Communication Design

## Communication Patterns

The system uses two communication patterns:

| Pattern | Protocol | When Used |
|---|---|---|
| **Synchronous** | REST HTTP / WebSocket | Request-response, CRUD, real-time dashboard |
| **Asynchronous** | RabbitMQ AMQP | Frame delivery, detection results, alert fanout |

---

## Synchronous Communication Map

```
Browser ──HTTPS──► Nginx ──HTTP──► Backend :5000
                              │
                              ├──HTTP──► AI-Service :8000  (frame detect)
                              ├──TCP───► PostgreSQL  :5432  (EF Core)
                              ├──Bolt──► Neo4j       :7687  (graph queries)
                              └──TCP───► Redis        :6379  (cache/session)

Browser ──WSS───► Nginx ──WS──► Backend :5000/hubs/alerts  (SignalR)
```

### REST API Contracts

| Caller | Target | Endpoint | Method | Purpose |
|---|---|---|---|---|
| Browser | Backend | `/api/auth/login` | POST | Authenticate, get JWT |
| Browser | Backend | `/api/cameras` | GET/POST | List / create cameras |
| Browser | Backend | `/api/cameras/{id}/stream/start` | POST | Start detection job |
| Browser | Backend | `/api/detections` | GET | Query detection history |
| Browser | Backend | `/api/alerts` | GET | List open alerts |
| Browser | Backend | `/api/alerts/{id}/acknowledge` | PATCH | Ack an alert |
| Browser | Backend | `/api/dashboard/stats` | GET | KPI summary |
| Backend | AI-Service | `/detect/` | POST | Synchronous frame inference |
| Backend | AI-Service | `/stream/start` | POST | Start RTSP consumer |
| Backend | AI-Service | `/health/ready` | GET | Readiness check |

### WebSocket / SignalR

| Hub | Path | Direction | Event | Payload |
|---|---|---|---|---|
| AlertHub | `/hubs/alerts` | Server → Client | `ReceiveAlert` | `AlertNotification` |
| AlertHub | `/hubs/alerts` | Server → Client | `ReceiveDetection` | `DetectionNotification` |
| AlertHub | `/hubs/alerts` | Client → Server | `SubscribeToCamera` | `cameraId: string` |
| AlertHub | `/hubs/alerts` | Client → Server | `UnsubscribeFromCamera` | `cameraId: string` |

---

## Asynchronous Communication Map (RabbitMQ)

```
Backend                  RabbitMQ                AI-Service
  │                          │                        │
  ├──publish──► camera.frames (direct exchange)        │
  │             routing_key: frames.detect             │
  │                          │                        │
  │                          └──route──► frames.detect (queue)
  │                                          │         │
  │                                          └─consume─►│
  │                                                     │  YOLO inference
  │                          ai.results (direct)       │
  │                          ◄──publish────────────────┤
  │              routing_key: results.persist           │
  │◄──consume──── results.persist (queue)               │
  │                                                     │
  ├─persist──► PostgreSQL                               │
  ├─sync─────► Neo4j                                    │
  │                                                     │
  └──publish──► alerts.fanout (fanout exchange)
                      │
                      └──route──► alerts.notify (queue)
                                       │
                           Backend consumes → SignalR push
```

### Exchange / Queue Reference

| Exchange | Type | Durable | Queue | Consumer | TTL | DLX |
|---|---|---|---|---|---|---|
| `camera.frames` | direct | ✅ | `frames.detect` | AI-Service | 30s | `dlx.dead-letters` |
| `ai.results` | direct | ✅ | `results.persist` | Backend | 5min | `dlx.dead-letters` |
| `alerts.fanout` | fanout | ✅ | `alerts.notify` | Backend | 60s | — |
| `dlx.dead-letters` | direct | ✅ | `dlx.failed` | (monitoring) | — | — |

### Message Schemas

#### FrameMessage (camera.frames → frames.detect)
```json
{
  "job_id": "uuid",
  "camera_id": "uuid",
  "frame_number": 1234,
  "timestamp": "2026-09-18T14:00:00Z",
  "image_data": "<base64-encoded-jpeg>"
}
```

#### ResultMessage (ai.results → results.persist)
```json
{
  "job_id": "uuid",
  "camera_id": "uuid",
  "frame_number": 1234,
  "timestamp": "2026-09-18T14:00:00Z",
  "detections": [
    { "label": "cell phone", "confidence": 0.87, "x": 120, "y": 80, "width": 60, "height": 120, "track_id": 5 }
  ],
  "phone_detected": true,
  "total_phones": 1,
  "processing_time_ms": 42.5,
  "model_version": "yolov8n"
}
```

---

## Resilience Patterns

| Pattern | Where Applied | Config |
|---|---|---|
| Retry (exponential backoff) | Backend → AI-Service HTTP | 3 retries, 2^n seconds |
| Circuit Breaker | Backend → AI-Service HTTP | 5 failures → 30s open |
| Message TTL + DLX | RabbitMQ queues | Frame: 30s, Result: 5min |
| Prefetch = 1 | RabbitMQ consumer | Back-pressure on AI-Service |
| Robust connection | aio-pika RabbitMQ | Auto-reconnect every 5s |
| Redis fallback | Backend cache | Cache-aside pattern |
