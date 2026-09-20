-- =============================================================================
-- AI-CAMERA-SYSTEM — PostgreSQL Sample Data (v2)
-- =============================================================================
-- Representative seed data for development and demo environments.
-- All password hashes are bcrypt(cost=12) of 'Admin@123' / 'Operator@123'.
-- CHANGE ALL CREDENTIALS BEFORE ANY NON-DEVELOPMENT USE.
-- =============================================================================

-- =============================================================================
-- USERS
-- =============================================================================

INSERT INTO users (id, username, password_hash, full_name, role, status) VALUES
(
    'u0000001-0000-0000-0000-000000000001',
    'admin',
    '$2a$12$LQv3c1yqBWVHxkd0LHAkCOYz6TtxMQJqhN8/LewdBPj2NVo.lXDGu',
    'System Administrator',
    'admin',
    'active'
),
(
    'u0000002-0000-0000-0000-000000000002',
    'operator1',
    '$2a$12$92fMc5Q9V5.MuR6nDaF0zeH/9MRbqI8Y4s.1J7u3CXM9a6VyN8p9e',
    'Nguyen Van An',
    'operator',
    'active'
),
(
    'u0000003-0000-0000-0000-000000000003',
    'operator2',
    '$2a$12$92fMc5Q9V5.MuR6nDaF0zeH/9MRbqI8Y4s.1J7u3CXM9a6VyN8p9e',
    'Tran Thi Bich',
    'operator',
    'active'
),
(
    'u0000004-0000-0000-0000-000000000004',
    'viewer1',
    '$2a$12$92fMc5Q9V5.MuR6nDaF0zeH/9MRbqI8Y4s.1J7u3CXM9a6VyN8p9e',
    'Le Minh Duc',
    'viewer',
    'active'
),
(
    'u0000005-0000-0000-0000-000000000005',
    'suspended_user',
    '$2a$12$92fMc5Q9V5.MuR6nDaF0zeH/9MRbqI8Y4s.1J7u3CXM9a6VyN8p9e',
    'Old Employee',
    'viewer',
    'suspended'
);

-- =============================================================================
-- CAMERAS
-- =============================================================================

INSERT INTO cameras (id, name, location, rtsp_url, status, fps, resolution_width, resolution_height, description) VALUES
(
    'c0000001-0000-0000-0000-000000000001',
    'Lobby Camera 01',
    'Ground Floor - Main Entrance Lobby',
    'rtsp://192.168.1.100:554/stream/main',
    'online',
    25,
    1920,
    1080,
    'Wide-angle camera covering the full lobby and reception desk'
),
(
    'c0000002-0000-0000-0000-000000000002',
    'Floor 2 Camera 01',
    'Second Floor - Open Office Area (East)',
    'rtsp://192.168.1.101:554/stream/main',
    'online',
    15,
    1280,
    720,
    'Covers the eastern open-plan office desks — 40 workstations'
),
(
    'c0000003-0000-0000-0000-000000000003',
    'Floor 2 Camera 02',
    'Second Floor - Open Office Area (West)',
    'rtsp://192.168.1.102:554/stream/main',
    'online',
    15,
    1280,
    720,
    'Covers the western open-plan office desks — 35 workstations'
),
(
    'c0000004-0000-0000-0000-000000000004',
    'Meeting Room A',
    'Third Floor - Conference Room A',
    'rtsp://192.168.1.103:554/stream/main',
    'offline',
    10,
    1280,
    720,
    'Pan-tilt camera for meeting room oversight'
),
(
    'c0000005-0000-0000-0000-000000000005',
    'Canteen Camera 01',
    'Ground Floor - Staff Canteen',
    'rtsp://192.168.1.104:554/stream/main',
    'maintenance',
    10,
    1920,
    1080,
    'Canteen overview — scheduled maintenance this week'
);

-- =============================================================================
-- DETECTIONS
-- =============================================================================

INSERT INTO detections (id, camera_id, object_type, confidence, bounding_box, image_url, timestamp, frame_number, track_id) VALUES
-- Detection 1: High-confidence phone detection on Lobby Camera
(
    'd0000001-0000-0000-0000-000000000001',
    'c0000001-0000-0000-0000-000000000001',
    'cell_phone',
    0.9241,
    '{"x": 340, "y": 210, "width": 48, "height": 92}',
    'https://storage.ai-camera.local/detections/d0000001/thumb.jpg',
    NOW() - INTERVAL '2 hours',
    18420,
    101
),
-- Detection 2: Medium-confidence phone — same camera, different person
(
    'd0000002-0000-0000-0000-000000000002',
    'c0000001-0000-0000-0000-000000000001',
    'cell_phone',
    0.7834,
    '{"x": 820, "y": 315, "width": 42, "height": 88}',
    'https://storage.ai-camera.local/detections/d0000002/thumb.jpg',
    NOW() - INTERVAL '1 hour 45 minutes',
    20156,
    102
),
-- Detection 3: Phone detected on Floor 2 East
(
    'd0000003-0000-0000-0000-000000000003',
    'c0000002-0000-0000-0000-000000000002',
    'cell_phone',
    0.8567,
    '{"x": 530, "y": 180, "width": 44, "height": 90}',
    'https://storage.ai-camera.local/detections/d0000003/thumb.jpg',
    NOW() - INTERVAL '1 hour',
    9812,
    201
),
-- Detection 4: Lower confidence — borderline
(
    'd0000004-0000-0000-0000-000000000004',
    'c0000002-0000-0000-0000-000000000002',
    'cell_phone',
    0.4823,
    '{"x": 720, "y": 250, "width": 38, "height": 80}',
    'https://storage.ai-camera.local/detections/d0000004/thumb.jpg',
    NOW() - INTERVAL '30 minutes',
    11240,
    202
),
-- Detection 5: High-confidence on Floor 2 West
(
    'd0000005-0000-0000-0000-000000000005',
    'c0000003-0000-0000-0000-000000000003',
    'cell_phone',
    0.9612,
    '{"x": 410, "y": 200, "width": 50, "height": 95}',
    'https://storage.ai-camera.local/detections/d0000005/thumb.jpg',
    NOW() - INTERVAL '15 minutes',
    5601,
    301
);

-- =============================================================================
-- ALERTS
-- =============================================================================

INSERT INTO alerts (id, detection_id, severity, message, status, created_at) VALUES
-- Alert 1: High severity — acknowledged by operator1
(
    'a0000001-0000-0000-0000-000000000001',
    'd0000001-0000-0000-0000-000000000001',
    'high',
    'Mobile phone usage detected in Lobby Camera 01 with high confidence (92.4%). Person ID: Track #101.',
    'acknowledged',
    NOW() - INTERVAL '2 hours'
),
-- Alert 2: Medium severity — still open
(
    'a0000002-0000-0000-0000-000000000002',
    'd0000002-0000-0000-0000-000000000002',
    'medium',
    'Mobile phone detected in Lobby Camera 01 (confidence: 78.3%). Track #102.',
    'open',
    NOW() - INTERVAL '1 hour 45 minutes'
),
-- Alert 3: Critical — open
(
    'a0000003-0000-0000-0000-000000000003',
    'd0000003-0000-0000-0000-000000000003',
    'critical',
    'Phone usage detected in restricted zone: Floor 2 East Office. Confidence: 85.7%. Track #201.',
    'open',
    NOW() - INTERVAL '1 hour'
),
-- Alert 4: Low severity — resolved
(
    'a0000004-0000-0000-0000-000000000004',
    'd0000004-0000-0000-0000-000000000004',
    'low',
    'Possible phone detection in Floor 2 East (low confidence: 48.2%). Review recommended.',
    'resolved',
    NOW() - INTERVAL '30 minutes'
),
-- Alert 5: High severity — open (most recent)
(
    'a0000005-0000-0000-0000-000000000005',
    'd0000005-0000-0000-0000-000000000005',
    'high',
    'Phone usage detected in Floor 2 West Office. Confidence: 96.1%. Track #301.',
    'open',
    NOW() - INTERVAL '15 minutes'
);

-- Back-fill acknowledgement data
UPDATE alerts SET
    acknowledged_by = 'u0000002-0000-0000-0000-000000000002',
    acknowledged_at = NOW() - INTERVAL '1 hour 55 minutes'
WHERE id = 'a0000001-0000-0000-0000-000000000001';

UPDATE alerts SET
    acknowledged_by = 'u0000003-0000-0000-0000-000000000003',
    acknowledged_at = NOW() - INTERVAL '25 minutes',
    resolved_by     = 'u0000003-0000-0000-0000-000000000003',
    resolved_at     = NOW() - INTERVAL '20 minutes',
    resolution_note = 'Reviewed footage — false positive due to badge scanner reflection.'
WHERE id = 'a0000004-0000-0000-0000-000000000004';

-- =============================================================================
-- AUDIT LOGS
-- =============================================================================

INSERT INTO audit_logs (user_id, action, resource_type, resource_id, new_values, ip_address, timestamp) VALUES
-- Login events
(
    'u0000001-0000-0000-0000-000000000001',
    'login', NULL, NULL,
    '{"method": "password"}',
    '10.0.1.10',
    NOW() - INTERVAL '3 hours'
),
(
    'u0000002-0000-0000-0000-000000000002',
    'login', NULL, NULL,
    '{"method": "password"}',
    '10.0.1.15',
    NOW() - INTERVAL '2 hours 30 minutes'
),
-- Camera creation by admin
(
    'u0000001-0000-0000-0000-000000000001',
    'create', 'camera', 'c0000001-0000-0000-0000-000000000001',
    '{"name": "Lobby Camera 01", "status": "offline"}',
    '10.0.1.10',
    NOW() - INTERVAL '1 day'
),
-- Alert acknowledgement by operator
(
    'u0000002-0000-0000-0000-000000000002',
    'acknowledge_alert', 'alert', 'a0000001-0000-0000-0000-000000000001',
    '{"status": "acknowledged", "alert_id": "a0000001-0000-0000-0000-000000000001"}',
    '10.0.1.15',
    NOW() - INTERVAL '1 hour 55 minutes'
),
-- Alert resolution by operator2
(
    'u0000003-0000-0000-0000-000000000003',
    'resolve_alert', 'alert', 'a0000004-0000-0000-0000-000000000004',
    '{"status": "resolved", "note": "false positive"}',
    '10.0.1.22',
    NOW() - INTERVAL '20 minutes'
),
-- Stream start
(
    'u0000002-0000-0000-0000-000000000002',
    'start_stream', 'camera', 'c0000002-0000-0000-0000-000000000002',
    '{"camera_id": "c0000002-0000-0000-0000-000000000002"}',
    '10.0.1.15',
    NOW() - INTERVAL '2 hours'
);
