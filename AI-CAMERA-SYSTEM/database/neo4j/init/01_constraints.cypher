// =============================================================================
// AI-CAMERA-SYSTEM — Neo4j Graph Schema
// =============================================================================
// Nodes:         Person · Phone · Camera · Location · DetectionEvent
// Relationships: USES · DETECTED_AT · LOCATED_IN · CREATED · SEEN_AT · MOVED_TO
//
// Run order:  01_constraints.cypher → 02_indexes.cypher → 03_graph_data.cypher
// =============================================================================

// ─────────────────────────────────────────────────────────────────────────────
// 1. CONSTRAINTS (uniqueness + existence)
// ─────────────────────────────────────────────────────────────────────────────

// Person — identified by an anonymous UUID (never stores PII by default)
CREATE CONSTRAINT person_id_unique IF NOT EXISTS
    FOR (p:Person) REQUIRE p.id IS UNIQUE;

CREATE CONSTRAINT person_id_not_null IF NOT EXISTS
    FOR (p:Person) REQUIRE p.id IS NOT NULL;

// Phone — identified by track_id assigned by ByteTrack
CREATE CONSTRAINT phone_track_id_unique IF NOT EXISTS
    FOR (ph:Phone) REQUIRE ph.trackId IS UNIQUE;

// Camera — mirrors the PostgreSQL camera UUID
CREATE CONSTRAINT camera_id_unique IF NOT EXISTS
    FOR (c:Camera) REQUIRE c.id IS UNIQUE;

CREATE CONSTRAINT camera_name_not_null IF NOT EXISTS
    FOR (c:Camera) REQUIRE c.name IS NOT NULL;

// Location — physical place where cameras are installed
CREATE CONSTRAINT location_id_unique IF NOT EXISTS
    FOR (l:Location) REQUIRE l.id IS UNIQUE;

CREATE CONSTRAINT location_name_not_null IF NOT EXISTS
    FOR (l:Location) REQUIRE l.name IS NOT NULL;

// DetectionEvent — mirrors the PostgreSQL detection UUID
CREATE CONSTRAINT detection_event_id_unique IF NOT EXISTS
    FOR (d:DetectionEvent) REQUIRE d.id IS UNIQUE;

// =============================================================================
// 2. INDEXES
// =============================================================================

// Person
CREATE INDEX person_label_idx IF NOT EXISTS
    FOR (p:Person) ON (p.label);

CREATE INDEX person_first_seen_idx IF NOT EXISTS
    FOR (p:Person) ON (p.firstSeenAt);

CREATE INDEX person_last_seen_idx IF NOT EXISTS
    FOR (p:Person) ON (p.lastSeenAt);

// Phone
CREATE INDEX phone_track_id_idx IF NOT EXISTS
    FOR (ph:Phone) ON (ph.trackId);

CREATE INDEX phone_label_idx IF NOT EXISTS
    FOR (ph:Phone) ON (ph.label);

// Camera
CREATE INDEX camera_status_idx IF NOT EXISTS
    FOR (c:Camera) ON (c.status);

CREATE INDEX camera_location_name_idx IF NOT EXISTS
    FOR (c:Camera) ON (c.locationName);

// Location
CREATE INDEX location_name_idx IF NOT EXISTS
    FOR (l:Location) ON (l.name);

CREATE INDEX location_floor_idx IF NOT EXISTS
    FOR (l:Location) ON (l.floor);

// DetectionEvent
CREATE INDEX detection_event_timestamp_idx IF NOT EXISTS
    FOR (d:DetectionEvent) ON (d.timestamp);

CREATE INDEX detection_event_confidence_idx IF NOT EXISTS
    FOR (d:DetectionEvent) ON (d.confidence);

CREATE INDEX detection_event_phone_detected_idx IF NOT EXISTS
    FOR (d:DetectionEvent) ON (d.phoneDetected);

// Relationship indexes (Neo4j 5.x+)
CREATE INDEX rel_detected_at_timestamp_idx IF NOT EXISTS
    FOR ()-[r:DETECTED_AT]-() ON (r.timestamp);

CREATE INDEX rel_uses_first_seen_idx IF NOT EXISTS
    FOR ()-[r:USES]-() ON (r.firstSeenAt);

CREATE INDEX rel_seen_at_timestamp_idx IF NOT EXISTS
    FOR ()-[r:SEEN_AT]-() ON (r.timestamp);
