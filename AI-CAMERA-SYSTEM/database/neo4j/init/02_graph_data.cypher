// =============================================================================
// AI-CAMERA-SYSTEM — Neo4j Sample Graph Data
// =============================================================================
// Loads representative nodes and relationships to demonstrate the full
// graph model for behavior analysis and relationship traversal.
//
// Graph Model:
//
//   (Person)-[:USES]->(Phone)
//   (Phone)-[:DETECTED_AT]->(Camera)
//   (Camera)-[:LOCATED_IN]->(Location)
//   (Person)-[:CREATED]->(DetectionEvent)
//   (Person)-[:SEEN_AT {timestamp}]->(Location)
//   (DetectionEvent)-[:CAPTURED_BY]->(Camera)
//   (DetectionEvent)-[:INVOLVES]->(Phone)
//
// =============================================================================

// ─────────────────────────────────────────────────────────────────────────────
// LOCATIONS
// ─────────────────────────────────────────────────────────────────────────────

MERGE (lobby:Location {id: 'loc-001'})
SET lobby += {
    name:        'Main Entrance Lobby',
    floor:       'Ground Floor',
    building:    'Headquarters',
    description: 'Main lobby with reception desk — high traffic area'
};

MERGE (floor2east:Location {id: 'loc-002'})
SET floor2east += {
    name:        'Open Office East',
    floor:       'Second Floor',
    building:    'Headquarters',
    description: '40-seat open-plan office — east wing'
};

MERGE (floor2west:Location {id: 'loc-003'})
SET floor2west += {
    name:        'Open Office West',
    floor:       'Second Floor',
    building:    'Headquarters',
    description: '35-seat open-plan office — west wing'
};

MERGE (meetingA:Location {id: 'loc-004'})
SET meetingA += {
    name:        'Conference Room A',
    floor:       'Third Floor',
    building:    'Headquarters',
    description: 'Primary conference room — 20-person capacity'
};

MERGE (canteen:Location {id: 'loc-005'})
SET canteen += {
    name:        'Staff Canteen',
    floor:       'Ground Floor',
    building:    'Headquarters',
    description: 'Staff dining and break area'
};

// ─────────────────────────────────────────────────────────────────────────────
// CAMERAS
// ─────────────────────────────────────────────────────────────────────────────

MERGE (cam1:Camera {id: 'c0000001-0000-0000-0000-000000000001'})
SET cam1 += {
    name:         'Lobby Camera 01',
    locationName: 'Ground Floor - Main Entrance Lobby',
    status:       'online',
    fps:          25,
    rtspUrl:      'rtsp://192.168.1.100:554/stream/main'
};

MERGE (cam2:Camera {id: 'c0000002-0000-0000-0000-000000000002'})
SET cam2 += {
    name:         'Floor 2 Camera 01',
    locationName: 'Second Floor - Open Office Area (East)',
    status:       'online',
    fps:          15,
    rtspUrl:      'rtsp://192.168.1.101:554/stream/main'
};

MERGE (cam3:Camera {id: 'c0000003-0000-0000-0000-000000000003'})
SET cam3 += {
    name:         'Floor 2 Camera 02',
    locationName: 'Second Floor - Open Office Area (West)',
    status:       'online',
    fps:          15,
    rtspUrl:      'rtsp://192.168.1.102:554/stream/main'
};

MERGE (cam4:Camera {id: 'c0000004-0000-0000-0000-000000000004'})
SET cam4 += {
    name:         'Meeting Room A',
    locationName: 'Third Floor - Conference Room A',
    status:       'offline',
    fps:          10,
    rtspUrl:      'rtsp://192.168.1.103:554/stream/main'
};

// ── Camera LOCATED_IN Location ────────────────────────────────────────────────
MATCH (c:Camera {id: 'c0000001-0000-0000-0000-000000000001'}), (l:Location {id: 'loc-001'})
MERGE (c)-[:LOCATED_IN]->(l);

MATCH (c:Camera {id: 'c0000002-0000-0000-0000-000000000002'}), (l:Location {id: 'loc-002'})
MERGE (c)-[:LOCATED_IN]->(l);

MATCH (c:Camera {id: 'c0000003-0000-0000-0000-000000000003'}), (l:Location {id: 'loc-003'})
MERGE (c)-[:LOCATED_IN]->(l);

MATCH (c:Camera {id: 'c0000004-0000-0000-0000-000000000004'}), (l:Location {id: 'loc-004'})
MERGE (c)-[:LOCATED_IN]->(l);

// ─────────────────────────────────────────────────────────────────────────────
// PERSONS (anonymous — identified by visual tracking ID only)
// ─────────────────────────────────────────────────────────────────────────────

MERGE (p1:Person {id: 'person-001'})
SET p1 += {
    label:       'Unknown Person #001',
    firstSeenAt: datetime('2026-09-18T10:00:00Z'),
    lastSeenAt:  datetime('2026-09-18T12:30:00Z'),
    alertCount:  2
};

MERGE (p2:Person {id: 'person-002'})
SET p2 += {
    label:       'Unknown Person #002',
    firstSeenAt: datetime('2026-09-18T10:15:00Z'),
    lastSeenAt:  datetime('2026-09-18T10:45:00Z'),
    alertCount:  1
};

MERGE (p3:Person {id: 'person-003'})
SET p3 += {
    label:       'Unknown Person #003',
    firstSeenAt: datetime('2026-09-18T11:00:00Z'),
    lastSeenAt:  datetime('2026-09-18T14:00:00Z'),
    alertCount:  3
};

MERGE (p4:Person {id: 'person-004'})
SET p4 += {
    label:       'Unknown Person #004',
    firstSeenAt: datetime('2026-09-18T13:30:00Z'),
    lastSeenAt:  datetime('2026-09-18T13:45:00Z'),
    alertCount:  1
};

// ─────────────────────────────────────────────────────────────────────────────
// PHONES (anonymous — identified by ByteTrack ID)
// ─────────────────────────────────────────────────────────────────────────────

MERGE (ph1:Phone {trackId: 101})
SET ph1 += {
    label:         'Phone Track #101',
    firstSeenAt:   datetime('2026-09-18T10:00:00Z'),
    lastSeenAt:    datetime('2026-09-18T12:30:00Z'),
    detectionCount: 12
};

MERGE (ph2:Phone {trackId: 102})
SET ph2 += {
    label:         'Phone Track #102',
    firstSeenAt:   datetime('2026-09-18T10:15:00Z'),
    lastSeenAt:    datetime('2026-09-18T10:45:00Z'),
    detectionCount: 5
};

MERGE (ph3:Phone {trackId: 201})
SET ph3 += {
    label:         'Phone Track #201',
    firstSeenAt:   datetime('2026-09-18T11:00:00Z'),
    lastSeenAt:    datetime('2026-09-18T14:00:00Z'),
    detectionCount: 28
};

MERGE (ph4:Phone {trackId: 301})
SET ph4 += {
    label:         'Phone Track #301',
    firstSeenAt:   datetime('2026-09-18T13:30:00Z'),
    lastSeenAt:    datetime('2026-09-18T13:45:00Z'),
    detectionCount: 8
};

// ── Person USES Phone ─────────────────────────────────────────────────────────
MATCH (p:Person {id: 'person-001'}), (ph:Phone {trackId: 101})
MERGE (p)-[r:USES]->(ph)
SET r += { firstSeenAt: datetime('2026-09-18T10:00:00Z'), confidence: 0.91 };

MATCH (p:Person {id: 'person-002'}), (ph:Phone {trackId: 102})
MERGE (p)-[r:USES]->(ph)
SET r += { firstSeenAt: datetime('2026-09-18T10:15:00Z'), confidence: 0.78 };

MATCH (p:Person {id: 'person-003'}), (ph:Phone {trackId: 201})
MERGE (p)-[r:USES]->(ph)
SET r += { firstSeenAt: datetime('2026-09-18T11:00:00Z'), confidence: 0.86 };

MATCH (p:Person {id: 'person-004'}), (ph:Phone {trackId: 301})
MERGE (p)-[r:USES]->(ph)
SET r += { firstSeenAt: datetime('2026-09-18T13:30:00Z'), confidence: 0.96 };

// ── Phone DETECTED_AT Camera ──────────────────────────────────────────────────
MATCH (ph:Phone {trackId: 101}), (c:Camera {id: 'c0000001-0000-0000-0000-000000000001'})
MERGE (ph)-[r:DETECTED_AT]->(c)
SET r += {
    timestamp:      datetime('2026-09-18T10:00:00Z'),
    confidence:     0.9241,
    detectionCount: 12
};

MATCH (ph:Phone {trackId: 102}), (c:Camera {id: 'c0000001-0000-0000-0000-000000000001'})
MERGE (ph)-[r:DETECTED_AT]->(c)
SET r += {
    timestamp:      datetime('2026-09-18T10:15:00Z'),
    confidence:     0.7834,
    detectionCount: 5
};

MATCH (ph:Phone {trackId: 201}), (c:Camera {id: 'c0000002-0000-0000-0000-000000000002'})
MERGE (ph)-[r:DETECTED_AT]->(c)
SET r += {
    timestamp:      datetime('2026-09-18T11:00:00Z'),
    confidence:     0.8567,
    detectionCount: 28
};

// Person #003 also moved to Floor 2 West — detected by cam3
MATCH (ph:Phone {trackId: 201}), (c:Camera {id: 'c0000003-0000-0000-0000-000000000003'})
MERGE (ph)-[r:DETECTED_AT]->(c)
SET r += {
    timestamp:      datetime('2026-09-18T13:00:00Z'),
    confidence:     0.9612,
    detectionCount: 8
};

MATCH (ph:Phone {trackId: 301}), (c:Camera {id: 'c0000003-0000-0000-0000-000000000003'})
MERGE (ph)-[r:DETECTED_AT]->(c)
SET r += {
    timestamp:      datetime('2026-09-18T13:30:00Z'),
    confidence:     0.9612,
    detectionCount: 8
};

// ─────────────────────────────────────────────────────────────────────────────
// DETECTION EVENTS
// ─────────────────────────────────────────────────────────────────────────────

MERGE (de1:DetectionEvent {id: 'd0000001-0000-0000-0000-000000000001'})
SET de1 += {
    timestamp:     datetime('2026-09-18T10:00:00Z'),
    confidence:    0.9241,
    phoneDetected: true,
    frameNumber:   18420,
    imageUrl:      'https://storage.ai-camera.local/detections/d0000001/thumb.jpg',
    alertTriggered: true,
    alertSeverity:  'high'
};

MERGE (de2:DetectionEvent {id: 'd0000002-0000-0000-0000-000000000002'})
SET de2 += {
    timestamp:     datetime('2026-09-18T10:15:00Z'),
    confidence:    0.7834,
    phoneDetected: true,
    frameNumber:   20156,
    imageUrl:      'https://storage.ai-camera.local/detections/d0000002/thumb.jpg',
    alertTriggered: true,
    alertSeverity:  'medium'
};

MERGE (de3:DetectionEvent {id: 'd0000003-0000-0000-0000-000000000003'})
SET de3 += {
    timestamp:     datetime('2026-09-18T11:00:00Z'),
    confidence:    0.8567,
    phoneDetected: true,
    frameNumber:   9812,
    imageUrl:      'https://storage.ai-camera.local/detections/d0000003/thumb.jpg',
    alertTriggered: true,
    alertSeverity:  'critical'
};

MERGE (de4:DetectionEvent {id: 'd0000004-0000-0000-0000-000000000004'})
SET de4 += {
    timestamp:     datetime('2026-09-18T13:30:00Z'),
    confidence:    0.9612,
    phoneDetected: true,
    frameNumber:   5601,
    imageUrl:      'https://storage.ai-camera.local/detections/d0000005/thumb.jpg',
    alertTriggered: true,
    alertSeverity:  'high'
};

// ── Person CREATED DetectionEvent ─────────────────────────────────────────────
MATCH (p:Person {id: 'person-001'}), (de:DetectionEvent {id: 'd0000001-0000-0000-0000-000000000001'})
MERGE (p)-[:CREATED]->(de);

MATCH (p:Person {id: 'person-002'}), (de:DetectionEvent {id: 'd0000002-0000-0000-0000-000000000002'})
MERGE (p)-[:CREATED]->(de);

MATCH (p:Person {id: 'person-003'}), (de:DetectionEvent {id: 'd0000003-0000-0000-0000-000000000003'})
MERGE (p)-[:CREATED]->(de);

MATCH (p:Person {id: 'person-004'}), (de:DetectionEvent {id: 'd0000004-0000-0000-0000-000000000004'})
MERGE (p)-[:CREATED]->(de);

// ── DetectionEvent CAPTURED_BY Camera ─────────────────────────────────────────
MATCH (de:DetectionEvent {id: 'd0000001-0000-0000-0000-000000000001'}), (c:Camera {id: 'c0000001-0000-0000-0000-000000000001'})
MERGE (de)-[:CAPTURED_BY]->(c);

MATCH (de:DetectionEvent {id: 'd0000002-0000-0000-0000-000000000002'}), (c:Camera {id: 'c0000001-0000-0000-0000-000000000001'})
MERGE (de)-[:CAPTURED_BY]->(c);

MATCH (de:DetectionEvent {id: 'd0000003-0000-0000-0000-000000000003'}), (c:Camera {id: 'c0000002-0000-0000-0000-000000000002'})
MERGE (de)-[:CAPTURED_BY]->(c);

MATCH (de:DetectionEvent {id: 'd0000004-0000-0000-0000-000000000004'}), (c:Camera {id: 'c0000003-0000-0000-0000-000000000003'})
MERGE (de)-[:CAPTURED_BY]->(c);

// ── DetectionEvent INVOLVES Phone ─────────────────────────────────────────────
MATCH (de:DetectionEvent {id: 'd0000001-0000-0000-0000-000000000001'}), (ph:Phone {trackId: 101})
MERGE (de)-[:INVOLVES]->(ph);

MATCH (de:DetectionEvent {id: 'd0000002-0000-0000-0000-000000000002'}), (ph:Phone {trackId: 102})
MERGE (de)-[:INVOLVES]->(ph);

MATCH (de:DetectionEvent {id: 'd0000003-0000-0000-0000-000000000003'}), (ph:Phone {trackId: 201})
MERGE (de)-[:INVOLVES]->(ph);

MATCH (de:DetectionEvent {id: 'd0000004-0000-0000-0000-000000000004'}), (ph:Phone {trackId: 301})
MERGE (de)-[:INVOLVES]->(ph);

// ── Person SEEN_AT Location (movement trail) ──────────────────────────────────
// Person #001: Lobby → Floor 2 East → Floor 2 West (movement trail)
MATCH (p:Person {id: 'person-001'}), (l:Location {id: 'loc-001'})
MERGE (p)-[r:SEEN_AT]->(l)
SET r += { timestamp: datetime('2026-09-18T10:00:00Z'), duration_seconds: 1800 };

MATCH (p:Person {id: 'person-002'}), (l:Location {id: 'loc-001'})
MERGE (p)-[r:SEEN_AT]->(l)
SET r += { timestamp: datetime('2026-09-18T10:15:00Z'), duration_seconds: 1800 };

MATCH (p:Person {id: 'person-003'}), (l:Location {id: 'loc-002'})
MERGE (p)-[r:SEEN_AT]->(l)
SET r += { timestamp: datetime('2026-09-18T11:00:00Z'), duration_seconds: 7200 };

// Person #003 also moved to West office
MATCH (p:Person {id: 'person-003'}), (l:Location {id: 'loc-003'})
MERGE (p)-[r:SEEN_AT]->(l)
SET r += { timestamp: datetime('2026-09-18T13:00:00Z'), duration_seconds: 3600 };

MATCH (p:Person {id: 'person-004'}), (l:Location {id: 'loc-003'})
MERGE (p)-[r:SEEN_AT]->(l)
SET r += { timestamp: datetime('2026-09-18T13:30:00Z'), duration_seconds: 900 };
