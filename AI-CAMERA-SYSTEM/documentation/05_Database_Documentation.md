# Database Documentation

The AI Camera Monitoring System employs a polyglot persistence architecture, utilizing both PostgreSQL for transactional relational data and Neo4j for graph-based behavioral analytics.

## PostgreSQL Schema (Entity Framework Core)

### 1. `Users`
Stores system accounts and Role-Based Access Control (RBAC).
- `Id` (UUID, PK)
- `Username` (Varchar, Unique)
- `PasswordHash` (Varchar)
- `FullName` (Varchar)
- `Role` (Enum: Admin, Manager, Viewer)
- `Status` (Enum: Active, Suspended)

### 2. `Cameras`
Stores configured RTSP endpoints.
- `Id` (UUID, PK)
- `Name` (Varchar)
- `Location` (Varchar)
- `RtspUrl` (Varchar)
- `Status` (Enum: Online, Offline)

### 3. `Detections`
Immutable ledger of AI-generated events.
- `Id` (UUID, PK)
- `CameraId` (UUID, FK -> Cameras)
- `ObjectType` (Enum: Person, CellPhone)
- `Confidence` (Decimal)
- `BoundingBox` (JSONB)
- `Timestamp` (DateTimeOffset)

### 4. `Alerts`
Actionable notifications generated from high-confidence detections.
- `Id` (UUID, PK)
- `DetectionId` (UUID, FK -> Detections)
- `Severity` (Enum: Critical, High, Medium, Low)
- `Status` (Enum: Open, Acknowledged, Resolved, Dismissed)

### 5. `AuditLogs`
Security compliance log tracing user mutations (e.g., resolving alerts, deleting cameras).

## Neo4j Graph Model
Used for complex traversal queries (e.g., finding if the same person was detected using a phone across multiple cameras on the same day).
- **Nodes**: `Person`, `Phone`, `Camera`, `Zone`
- **Edges**: `DETECTED_IN`, `HOLDING`, `LOCATED_IN`
