# Quality Assurance & Testing Plan

This document outlines the testing strategy for the AI Camera Monitoring System across Unit, API, Integration, and Performance testing phases.

## 1. Unit Testing
Ensures individual components and business logic function correctly in isolation.

### Backend (.NET)
- **Framework**: xUnit, Moq, FluentAssertions.
- **Targets**: 
  - Application Services (e.g., verifying `Alert` severity logic based on confidence scores).
  - Domain Entity factories (ensuring validation rules trigger on invalid data).
- **Command**: `dotnet test`

### Frontend (React)
- **Framework**: Vitest, React Testing Library.
- **Targets**: 
  - `useSignalR` hook logic.
  - Form validation on the Login and Add Camera pages.
- **Command**: `npm run test`

### AI Service (Python)
- **Framework**: Pytest.
- **Targets**: 
  - `EventGenerator`: Feed mock YOLO bounding box arrays and assert the correct JSON events are yielded.

## 2. API & Integration Testing
Ensures components communicate correctly across network boundaries.

### Backend API Tests
- Use **Postman** or **Bruno** collections to execute automated REST requests against the Swagger endpoints.
- Test JWT issuance, expiration, and RBAC endpoint protection (e.g., verify Viewer role gets 403 on `DELETE /api/cameras`).

### Pipeline Integration Test
- **Goal**: Verify RabbitMQ to SignalR flow.
- **Method**: 
  1. Spin up the Docker Compose stack.
  2. Use a Python script to publish a mock Detection payload directly to the RabbitMQ `ai.results` exchange.
  3. Verify the record appears in the PostgreSQL `Detections` table.
  4. Verify a connected WebSocket client receives the `ReceiveAlert` event.

## 3. Performance & Load Testing
Ensures the system can handle enterprise-scale traffic.

### Video Processing Load (AI Service)
- **Test**: Attach 10 simulated RTSP streams (playing a loop of a 1080p MP4 file).
- **Metric**: Ensure frame drop rate is acceptable and CPU/GPU utilization does not trigger OOM (Out of Memory) kills.

### WebSocket Fan-out Load (Backend)
- **Test**: Use `k6` to simulate 5,000 concurrent SignalR connections.
- **Action**: Fire 100 alerts per second via RabbitMQ.
- **Metric**: Ensure all 5,000 clients receive the alerts with sub-200ms latency. Ensure Redis backplane properly distributes the load.
