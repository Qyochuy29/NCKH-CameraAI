-- =============================================================================
-- AI-CAMERA-SYSTEM — PostgreSQL Complete Schema (v2)
-- =============================================================================
-- Replaces the initial scaffold schema with the full production design.
-- Executed automatically on first container start.
-- EF Core migrations manage subsequent changes.
-- =============================================================================

-- ── Extensions ────────────────────────────────────────────────────────────────
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";      -- uuid_generate_v4()
CREATE EXTENSION IF NOT EXISTS "pg_trgm";        -- fast LIKE / full-text search
CREATE EXTENSION IF NOT EXISTS "btree_gist";     -- GiST indexes on scalar types

-- =============================================================================
-- NOTE: Enum columns use VARCHAR so EF Core HasConversion<string>() works.
-- Values stored in PascalCase matching C# enum names: Admin/Manager/Viewer,
-- Active/Inactive, Online/Offline/Error/Maintenance, Low/Medium/High/Critical,
-- Open/Acknowledged/Resolved/Dismissed, CellPhone/Person/Unknown, etc.
-- =============================================================================

-- =============================================================================
-- TABLE: users
-- =============================================================================
-- Purpose: System users and authorization.
-- =============================================================================

CREATE TABLE users (
    -- ── Identity ──────────────────────────────────────────────────────────────
    id              UUID            PRIMARY KEY DEFAULT uuid_generate_v4(),

    -- ── Authentication ────────────────────────────────────────────────────────
    username        VARCHAR(100)    NOT NULL,
    password_hash   TEXT            NOT NULL,

    -- ── Profile ───────────────────────────────────────────────────────────────
    full_name       VARCHAR(255)    NOT NULL,

    -- ── Authorization ──────────────────────────────────────────────────────────────────
    role            VARCHAR(20)     NOT NULL    DEFAULT 'Viewer',
    status          VARCHAR(20)     NOT NULL    DEFAULT 'Active',

    -- ── Metadata ──────────────────────────────────────────────────────────────
    last_login_at   TIMESTAMPTZ,
    created_at      TIMESTAMPTZ     NOT NULL    DEFAULT NOW(),
    updated_at      TIMESTAMPTZ     NOT NULL    DEFAULT NOW(),

    -- ── Constraints ───────────────────────────────────────────────────────────
    CONSTRAINT uq_users_username    UNIQUE (username)
);

COMMENT ON TABLE  users                IS 'System users and authorization.';
COMMENT ON COLUMN users.id             IS 'Unique user identifier (UUID v4).';
COMMENT ON COLUMN users.username       IS 'Unique login name (case-insensitive enforced via index).';
COMMENT ON COLUMN users.password_hash  IS 'bcrypt hash of the user password (cost ≥ 12).';
COMMENT ON COLUMN users.full_name      IS 'Display name shown in the UI.';
COMMENT ON COLUMN users.role           IS 'admin | operator | viewer — controls access scope.';
COMMENT ON COLUMN users.status         IS 'active | inactive | suspended — soft enable/disable.';

-- =============================================================================
-- TABLE: cameras
-- =============================================================================
-- Purpose: CCTV camera registry with connection and operational metadata.
-- =============================================================================

CREATE TABLE cameras (
    -- ── Identity ──────────────────────────────────────────────────────────────
    id              UUID            PRIMARY KEY DEFAULT uuid_generate_v4(),

    -- ── Identification ────────────────────────────────────────────────────────
    name            VARCHAR(255)    NOT NULL,
    location        VARCHAR(500)    NOT NULL,   -- Human-readable location description

    -- ── Connection ────────────────────────────────────────────────────────────
    rtsp_url        TEXT            NOT NULL,   -- rtsp://user:pass@host:port/path

    -- ── Operational ──────────────────────────────────────────────────────────────────
    status          VARCHAR(20)     NOT NULL    DEFAULT 'Offline',
    fps             SMALLINT        NOT NULL    DEFAULT 25
                        CONSTRAINT chk_cameras_fps CHECK (fps BETWEEN 1 AND 120),

    -- ── Metadata ──────────────────────────────────────────────────────────────
    resolution_width    INT,
    resolution_height   INT,
    description         TEXT,
    last_seen_at        TIMESTAMPTZ,
    created_at          TIMESTAMPTZ NOT NULL    DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL    DEFAULT NOW(),

    -- ── Constraints ───────────────────────────────────────────────────────────
    CONSTRAINT uq_cameras_rtsp_url UNIQUE (rtsp_url)
);

COMMENT ON TABLE  cameras           IS 'CCTV camera registry.';
COMMENT ON COLUMN cameras.id        IS 'Unique camera identifier (UUID v4).';
COMMENT ON COLUMN cameras.name      IS 'Friendly name shown in the UI.';
COMMENT ON COLUMN cameras.location  IS 'Human-readable location string (e.g. "Floor 2 - East Wing").';
COMMENT ON COLUMN cameras.rtsp_url  IS 'RTSP stream URL including credentials (stored encrypted in prod).';
COMMENT ON COLUMN cameras.status    IS 'online | offline | error | maintenance.';
COMMENT ON COLUMN cameras.fps       IS 'Configured frame-per-second capture rate (1–120).';

-- =============================================================================
-- TABLE: detections
-- =============================================================================
-- Purpose: One record per object detected in a camera frame.
-- =============================================================================

CREATE TABLE detections (
    -- ── Identity ──────────────────────────────────────────────────────────────
    id              UUID            PRIMARY KEY DEFAULT uuid_generate_v4(),

    -- ── Foreign Keys ──────────────────────────────────────────────────────────
    camera_id       UUID            NOT NULL
                        REFERENCES cameras(id) ON DELETE CASCADE,

    -- ── Detection Payload ──────────────────────────────────────────────────────────
    object_type     VARCHAR(30)     NOT NULL    DEFAULT 'Unknown',
    confidence      DECIMAL(5,4)    NOT NULL
                        CONSTRAINT chk_detections_confidence CHECK (confidence BETWEEN 0 AND 1),

    -- ── Spatial Data ──────────────────────────────────────────────────────────
    -- JSON: {"x": int, "y": int, "width": int, "height": int}
    bounding_box    JSONB           NOT NULL,

    -- ── Evidence ──────────────────────────────────────────────────────────────
    image_url       TEXT,           -- Path / object-store key for the cropped frame thumbnail

    -- ── Time ──────────────────────────────────────────────────────────────────
    timestamp       TIMESTAMPTZ     NOT NULL    DEFAULT NOW(),

    -- ── Additional tracking metadata ──────────────────────────────────────────
    frame_number    BIGINT,
    track_id        INT,            -- ByteTrack persistent object ID across frames
    raw_frame_url   TEXT,           -- Full-frame evidence image
    metadata        JSONB           NOT NULL    DEFAULT '{}',

    -- ── Constraints ───────────────────────────────────────────────────────────
    CONSTRAINT chk_detections_bbox CHECK (
        bounding_box ? 'x' AND bounding_box ? 'y'
        AND bounding_box ? 'width' AND bounding_box ? 'height'
    )
);

COMMENT ON TABLE  detections                IS 'Individual object detection events from YOLO inference.';
COMMENT ON COLUMN detections.camera_id      IS 'FK → cameras. Cascade delete when camera is removed.';
COMMENT ON COLUMN detections.object_type    IS 'Detected class: cell_phone | person | unknown.';
COMMENT ON COLUMN detections.confidence     IS 'YOLO confidence score 0.0000–1.0000.';
COMMENT ON COLUMN detections.bounding_box   IS 'JSONB: {x, y, width, height} in pixels.';
COMMENT ON COLUMN detections.image_url      IS 'Object-store URL/path to the cropped detection thumbnail.';
COMMENT ON COLUMN detections.timestamp      IS 'UTC timestamp when the frame was captured.';
COMMENT ON COLUMN detections.track_id       IS 'ByteTrack persistent ID — links same physical object across frames.';

-- =============================================================================
-- TABLE: alerts
-- =============================================================================
-- Purpose: Actionable alert records derived from detection events.
-- =============================================================================

CREATE TABLE alerts (
    -- ── Identity ──────────────────────────────────────────────────────────────
    id              UUID            PRIMARY KEY DEFAULT uuid_generate_v4(),

    -- ── Foreign Keys ──────────────────────────────────────────────────────────
    detection_id    UUID
                        REFERENCES detections(id) ON DELETE SET NULL,

    -- ── Alert Content ─────────────────────────────────────────────────────────
    severity        VARCHAR(20)     NOT NULL    DEFAULT 'Medium',
    message         TEXT            NOT NULL,

    -- ── Workflow State ──────────────────────────────────────────────────────────────────
    status          VARCHAR(20)     NOT NULL    DEFAULT 'Open',

    -- ── Acknowledgement / Resolution ──────────────────────────────────────────
    acknowledged_by UUID            REFERENCES users(id) ON DELETE SET NULL,
    acknowledged_at TIMESTAMPTZ,
    resolved_by     UUID            REFERENCES users(id) ON DELETE SET NULL,
    resolved_at     TIMESTAMPTZ,
    resolution_note TEXT,

    -- ── Metadata ──────────────────────────────────────────────────────────────
    created_at      TIMESTAMPTZ     NOT NULL    DEFAULT NOW(),
    updated_at      TIMESTAMPTZ     NOT NULL    DEFAULT NOW(),

    -- ── Constraints ───────────────────────────────────────────────────────────
    CONSTRAINT chk_alerts_ack CHECK (
        (status IN ('Acknowledged','Resolved') AND acknowledged_at IS NOT NULL)
        OR status IN ('Open','Dismissed')
    )
);

COMMENT ON TABLE  alerts                IS 'Actionable alerts derived from detection events.';
COMMENT ON COLUMN alerts.detection_id   IS 'FK → detections. NULL if detection record was purged.';
COMMENT ON COLUMN alerts.severity       IS 'low | medium | high | critical.';
COMMENT ON COLUMN alerts.message        IS 'Human-readable alert description.';
COMMENT ON COLUMN alerts.status         IS 'open | acknowledged | resolved | dismissed.';
COMMENT ON COLUMN alerts.acknowledged_by IS 'FK → users. Operator who acknowledged the alert.';
COMMENT ON COLUMN alerts.resolved_by    IS 'FK → users. Operator who marked the alert resolved.';

-- =============================================================================
-- TABLE: audit_logs
-- =============================================================================
-- Purpose: Immutable record of user actions for compliance and forensics.
-- =============================================================================

CREATE TABLE audit_logs (
    -- ── Identity ──────────────────────────────────────────────────────────────
    id              BIGSERIAL       PRIMARY KEY,  -- Sequential for efficient time-range scans

    -- ── Foreign Keys ──────────────────────────────────────────────────────────
    user_id         UUID
                        REFERENCES users(id) ON DELETE SET NULL,

    -- ── Action ────────────────────────────────────────────────────────────────
    action          VARCHAR(50)     NOT NULL,
    resource_type   VARCHAR(100),               -- 'camera' | 'alert' | 'user' | etc.
    resource_id     UUID,                       -- ID of the affected resource

    -- ── Context ───────────────────────────────────────────────────────────────
    old_values      JSONB,          -- Snapshot before the change
    new_values      JSONB,          -- Snapshot after the change
    ip_address      INET,
    user_agent      TEXT,
    session_id      VARCHAR(128),

    -- ── Time ──────────────────────────────────────────────────────────────────
    timestamp       TIMESTAMPTZ     NOT NULL    DEFAULT NOW()
);

COMMENT ON TABLE  audit_logs                IS 'Immutable audit trail for compliance. Never UPDATE or DELETE rows.';
COMMENT ON COLUMN audit_logs.id             IS 'Sequential BIGINT — efficient for append-only time-range scans.';
COMMENT ON COLUMN audit_logs.user_id        IS 'FK → users. NULL if user was deleted (preserves log).';
COMMENT ON COLUMN audit_logs.action         IS 'login | logout | create | update | delete | etc.';
COMMENT ON COLUMN audit_logs.resource_type  IS 'The entity type affected (camera, alert, user, …).';
COMMENT ON COLUMN audit_logs.resource_id    IS 'UUID of the specific entity affected.';
COMMENT ON COLUMN audit_logs.old_values     IS 'JSON snapshot of the entity before modification.';
COMMENT ON COLUMN audit_logs.new_values     IS 'JSON snapshot of the entity after modification.';

-- =============================================================================
-- REFRESH TOKENS (supporting users table — JWT rotation)
-- =============================================================================

CREATE TABLE refresh_tokens (
    id              UUID            PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id         UUID            NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    token_hash      TEXT            NOT NULL UNIQUE,   -- SHA-256 of the raw token
    expires_at      TIMESTAMPTZ     NOT NULL,
    revoked_at      TIMESTAMPTZ,
    created_by_ip   INET,
    created_at      TIMESTAMPTZ     NOT NULL DEFAULT NOW()
);

COMMENT ON TABLE refresh_tokens IS 'JWT refresh token registry. Rotated on every use.';

-- =============================================================================
-- INDEXES
-- =============================================================================

-- ── users ─────────────────────────────────────────────────────────────────────
CREATE UNIQUE INDEX idx_users_username_lower
    ON users (LOWER(username));                        -- Case-insensitive unique login
CREATE INDEX idx_users_role
    ON users (role);
CREATE INDEX idx_users_status
    ON users (status);

-- ── cameras ───────────────────────────────────────────────────────────────────
CREATE INDEX idx_cameras_status
    ON cameras (status);
CREATE INDEX idx_cameras_location_trgm
    ON cameras USING GIN (location gin_trgm_ops);      -- Fast LIKE/ILIKE on location

-- ── detections ────────────────────────────────────────────────────────────────
CREATE INDEX idx_detections_camera_id
    ON detections (camera_id);
CREATE INDEX idx_detections_timestamp
    ON detections (timestamp DESC);                    -- Time-series queries
CREATE INDEX idx_detections_camera_timestamp
    ON detections (camera_id, timestamp DESC);         -- Per-camera time range
CREATE INDEX idx_detections_object_type
    ON detections (object_type);
CREATE INDEX idx_detections_confidence
    ON detections (confidence DESC);
CREATE INDEX idx_detections_track_id
    ON detections (track_id)
    WHERE track_id IS NOT NULL;
CREATE INDEX idx_detections_bounding_box
    ON detections USING GIN (bounding_box);            -- JSONB containment queries

-- ── alerts ────────────────────────────────────────────────────────────────────
CREATE INDEX idx_alerts_detection_id
    ON alerts (detection_id)
    WHERE detection_id IS NOT NULL;
CREATE INDEX idx_alerts_status
    ON alerts (status);
CREATE INDEX idx_alerts_severity
    ON alerts (severity);
CREATE INDEX idx_alerts_created_at
    ON alerts (created_at DESC);
CREATE INDEX idx_alerts_open                           -- Fast open-alert dashboard query
    ON alerts (created_at DESC)
    WHERE status = 'open';

-- ── audit_logs ────────────────────────────────────────────────────────────────
CREATE INDEX idx_audit_logs_user_id
    ON audit_logs (user_id)
    WHERE user_id IS NOT NULL;
CREATE INDEX idx_audit_logs_timestamp
    ON audit_logs (timestamp DESC);
CREATE INDEX idx_audit_logs_action
    ON audit_logs (action);
CREATE INDEX idx_audit_logs_resource
    ON audit_logs (resource_type, resource_id)
    WHERE resource_id IS NOT NULL;

-- ── refresh_tokens ────────────────────────────────────────────────────────────
CREATE INDEX idx_refresh_tokens_user_id
    ON refresh_tokens (user_id);
CREATE INDEX idx_refresh_tokens_expires_at
    ON refresh_tokens (expires_at)
    WHERE revoked_at IS NULL;

-- =============================================================================
-- AUTO-UPDATE updated_at TRIGGER
-- =============================================================================

CREATE OR REPLACE FUNCTION fn_set_updated_at()
RETURNS TRIGGER LANGUAGE plpgsql AS $$
BEGIN
    NEW.updated_at = NOW();
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_users_updated_at
    BEFORE UPDATE ON users
    FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();

CREATE TRIGGER trg_cameras_updated_at
    BEFORE UPDATE ON cameras
    FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();

CREATE TRIGGER trg_alerts_updated_at
    BEFORE UPDATE ON alerts
    FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();

-- =============================================================================
-- AUDIT LOG PROTECTION (prevent UPDATE / DELETE)
-- =============================================================================

CREATE OR REPLACE FUNCTION fn_protect_audit_logs()
RETURNS TRIGGER LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'audit_logs rows are immutable — UPDATE and DELETE are prohibited.';
END;
$$;

CREATE TRIGGER trg_audit_logs_immutable
    BEFORE UPDATE OR DELETE ON audit_logs
    FOR EACH ROW EXECUTE FUNCTION fn_protect_audit_logs();

-- =============================================================================
-- VIEWS (convenience)
-- =============================================================================

-- Active open alerts with joined camera info
CREATE OR REPLACE VIEW v_open_alerts AS
SELECT
    a.id,
    a.severity,
    a.message,
    a.status,
    a.created_at,
    d.camera_id,
    c.name    AS camera_name,
    c.location AS camera_location,
    d.object_type,
    d.confidence,
    d.image_url,
    d.timestamp AS detected_at
FROM alerts a
LEFT JOIN detections d ON a.detection_id = d.id
LEFT JOIN cameras    c ON d.camera_id    = c.id
WHERE a.status = 'open'
ORDER BY
    CASE a.severity
        WHEN 'critical' THEN 1
        WHEN 'high'     THEN 2
        WHEN 'medium'   THEN 3
        WHEN 'low'      THEN 4
    END,
    a.created_at DESC;

-- Per-camera detection counts (last 24 h)
CREATE OR REPLACE VIEW v_camera_detection_summary AS
SELECT
    c.id,
    c.name,
    c.location,
    c.status,
    COUNT(d.id)                                         AS total_detections_24h,
    COUNT(d.id) FILTER (WHERE d.object_type = 'cell_phone') AS phone_detections_24h,
    AVG(d.confidence)                                   AS avg_confidence,
    MAX(d.timestamp)                                    AS last_detection_at
FROM cameras c
LEFT JOIN detections d ON d.camera_id = c.id
    AND d.timestamp >= NOW() - INTERVAL '24 hours'
GROUP BY c.id, c.name, c.location, c.status;
