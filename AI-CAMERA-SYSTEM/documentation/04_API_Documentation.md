# API Documentation

The REST API is built with ASP.NET Core and follows RESTful conventions. It uses JWT Bearer authentication.
A Swagger/OpenAPI UI is available in development mode at `http://localhost:5000/swagger`.

## Authentication endpoints

### `POST /api/auth/login`
Authenticates a user and returns a JWT.
- **Request Body**: `{ "username": "admin", "password": "password" }`
- **Response**: `{ "data": { "accessToken": "ey...", "refreshToken": "abc...", "user": {...} } }`

### `POST /api/auth/refresh`
Refreshes an expired JWT using a valid refresh token.
- **Request Body**: `{ "refreshToken": "abc..." }`

## Camera Management (`/api/cameras`)

### `GET /api/cameras`
Lists cameras with pagination.
- **Query Params**: `page` (default: 1), `pageSize` (default: 10)
- **Roles Required**: Viewer, Manager, Admin

### `POST /api/cameras`
Registers a new camera.
- **Request Body**: `{ "name": "Lobby", "rtspUrl": "rtsp://...", "location": "Entrance", "fps": 25 }`
- **Roles Required**: Manager, Admin

### `DELETE /api/cameras/{id}`
Soft-deletes a camera.
- **Roles Required**: Admin

## Detections (`/api/detections`)

### `GET /api/detections`
Retrieves paginated historical detections.
- **Roles Required**: Viewer, Manager, Admin

## Alerts (`/api/alerts`)

### `GET /api/alerts`
Retrieves active system alerts.

### `PUT /api/alerts/{id}/resolve`
Resolves an active alert.
- **Roles Required**: Manager, Admin

## SignalR WebSockets (`/hubs/alerts`)
To connect to the real-time event bus, clients must pass the JWT token to the SignalR Hub.
- **Events Emitted**: `ReceiveAlert(AlertDto)`, `ReceiveDetection(DetectionDto)`
