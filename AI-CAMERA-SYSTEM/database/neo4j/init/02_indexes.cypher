// =============================================================================
// AI-CAMERA-SYSTEM — Neo4j Behavior Analysis Queries
// =============================================================================
// Production-ready Cypher queries for investigation and reporting.
// Parameters are passed at runtime ($cameraId, $since, etc.)
// =============================================================================

// ─────────────────────────────────────────────────────────────────────────────
// Q1. Full relationship graph for a specific Camera
//     → "Show me everything connected to Lobby Camera 01"
// ─────────────────────────────────────────────────────────────────────────────
MATCH (c:Camera {id: $cameraId})-[:LOCATED_IN]->(l:Location)
OPTIONAL MATCH (ph:Phone)-[det:DETECTED_AT]->(c)
OPTIONAL MATCH (p:Person)-[:USES]->(ph)
OPTIONAL MATCH (de:DetectionEvent)-[:CAPTURED_BY]->(c)
RETURN
    c.name          AS camera,
    l.name          AS location,
    p.id            AS personId,
    ph.trackId      AS phoneTrackId,
    det.confidence  AS confidence,
    det.detectionCount AS detectionCount,
    de.timestamp    AS eventTime
ORDER BY de.timestamp DESC
LIMIT 50;


// ─────────────────────────────────────────────────────────────────────────────
// Q2. Which persons have been detected using a phone in MULTIPLE locations?
//     → Identifies repeat offenders who move between areas
// ─────────────────────────────────────────────────────────────────────────────
MATCH (p:Person)-[:USES]->(ph:Phone)-[:DETECTED_AT]->(c:Camera)-[:LOCATED_IN]->(l:Location)
WITH p, COLLECT(DISTINCT l.name) AS locations, COUNT(DISTINCT l) AS locationCount
WHERE locationCount > 1
RETURN
    p.id            AS personId,
    p.alertCount    AS totalAlerts,
    locations       AS detectedInLocations,
    locationCount   AS numberOfLocations
ORDER BY locationCount DESC, p.alertCount DESC;


// ─────────────────────────────────────────────────────────────────────────────
// Q3. Movement trail for a specific Person
//     → Reconstruct the path a person took through the building
// ─────────────────────────────────────────────────────────────────────────────
MATCH (p:Person {id: $personId})-[r:SEEN_AT]->(l:Location)
RETURN
    l.name          AS location,
    l.floor         AS floor,
    r.timestamp     AS arrivedAt,
    r.duration_seconds AS durationSeconds
ORDER BY r.timestamp ASC;


// ─────────────────────────────────────────────────────────────────────────────
// Q4. Cameras with the highest phone detection frequency (last 24 h)
//     → Identify "hot zones" for policy enforcement
// ─────────────────────────────────────────────────────────────────────────────
MATCH (ph:Phone)-[r:DETECTED_AT]->(c:Camera)-[:LOCATED_IN]->(l:Location)
WHERE r.timestamp >= datetime() - duration('PT24H')
WITH c, l, COUNT(DISTINCT ph) AS uniquePhonesDetected, SUM(r.detectionCount) AS totalDetections
RETURN
    c.name                  AS camera,
    l.name                  AS location,
    l.floor                 AS floor,
    uniquePhonesDetected    AS uniquePhones,
    totalDetections         AS totalDetections
ORDER BY uniquePhonesDetected DESC;


// ─────────────────────────────────────────────────────────────────────────────
// Q5. Detection chain: Detection Event → Person → Phone → Camera → Location
//     → Full provenance trace for a specific detection event
// ─────────────────────────────────────────────────────────────────────────────
MATCH (de:DetectionEvent {id: $detectionEventId})
OPTIONAL MATCH (p:Person)-[:CREATED]->(de)
OPTIONAL MATCH (de)-[:INVOLVES]->(ph:Phone)
OPTIONAL MATCH (de)-[:CAPTURED_BY]->(c:Camera)-[:LOCATED_IN]->(l:Location)
RETURN
    de.id           AS detectionId,
    de.timestamp    AS detectionTime,
    de.confidence   AS confidence,
    de.alertSeverity AS alertSeverity,
    p.id            AS personId,
    ph.trackId      AS phoneTrackId,
    c.name          AS capturedBy,
    l.name          AS location,
    l.floor         AS floor;


// ─────────────────────────────────────────────────────────────────────────────
// Q6. Persons who were detected in a specific location within a time window
//     → Used for incident investigation (who was in Room A between 14:00–15:00?)
// ─────────────────────────────────────────────────────────────────────────────
MATCH (p:Person)-[r:SEEN_AT]->(l:Location {id: $locationId})
WHERE r.timestamp >= datetime($startTime)
  AND r.timestamp <= datetime($endTime)
OPTIONAL MATCH (p)-[:USES]->(ph:Phone)-[:DETECTED_AT]->(c:Camera)-[:LOCATED_IN]->(l)
RETURN
    p.id            AS personId,
    r.timestamp     AS seenAt,
    r.duration_seconds AS durationSeconds,
    ph.trackId      AS phoneTrackId,
    c.name          AS detectedByCamera
ORDER BY r.timestamp;


// ─────────────────────────────────────────────────────────────────────────────
// Q7. Persons with the most detection events overall (top offenders)
// ─────────────────────────────────────────────────────────────────────────────
MATCH (p:Person)-[:CREATED]->(de:DetectionEvent)
WITH p, COUNT(de) AS eventCount, AVG(de.confidence) AS avgConfidence
ORDER BY eventCount DESC
LIMIT 10
RETURN
    p.id            AS personId,
    p.firstSeenAt   AS firstSeen,
    p.lastSeenAt    AS lastSeen,
    eventCount      AS detectionEvents,
    round(avgConfidence * 100, 1) AS avgConfidencePct;


// ─────────────────────────────────────────────────────────────────────────────
// Q8. Graph path — was Person A and Person B ever in the same location at the same time?
//     → Useful for correlation analysis ("did two suspects appear together?")
// ─────────────────────────────────────────────────────────────────────────────
MATCH (p1:Person {id: $personId1})-[r1:SEEN_AT]->(l:Location)
MATCH (p2:Person {id: $personId2})-[r2:SEEN_AT]->(l)
WHERE abs(duration.between(r1.timestamp, r2.timestamp).seconds) <= 1800  // within 30 min
RETURN
    l.name                  AS sharedLocation,
    r1.timestamp            AS person1ArrivedAt,
    r2.timestamp            AS person2ArrivedAt,
    duration.between(r1.timestamp, r2.timestamp).seconds AS overlapSeconds;


// ─────────────────────────────────────────────────────────────────────────────
// Q9. Shortest path between two cameras (via shared persons / locations)
//     → Graph analytics: how connected are two camera zones?
// ─────────────────────────────────────────────────────────────────────────────
MATCH path = shortestPath(
    (c1:Camera {id: $cameraId1})-[*]-(c2:Camera {id: $cameraId2})
)
RETURN path, length(path) AS hops;


// ─────────────────────────────────────────────────────────────────────────────
// Q10. Daily detection summary grouped by Location (last 7 days)
//      → Time-series analysis for trend reporting
// ─────────────────────────────────────────────────────────────────────────────
MATCH (de:DetectionEvent)-[:CAPTURED_BY]->(c:Camera)-[:LOCATED_IN]->(l:Location)
WHERE de.timestamp >= datetime() - duration('P7D')
  AND de.phoneDetected = true
WITH
    l.name                              AS location,
    date(de.timestamp)                  AS detectionDate,
    COUNT(de)                           AS detectionCount,
    AVG(de.confidence)                  AS avgConfidence,
    SUM(CASE WHEN de.alertTriggered THEN 1 ELSE 0 END) AS alertsTriggered
RETURN location, detectionDate, detectionCount, round(avgConfidence * 100, 1) AS avgConfPct, alertsTriggered
ORDER BY detectionDate DESC, detectionCount DESC;


// ─────────────────────────────────────────────────────────────────────────────
// Q11. All phones detected at more than one camera
//      → Identifies if same phone was moved between zones (high-confidence tracking)
// ─────────────────────────────────────────────────────────────────────────────
MATCH (ph:Phone)-[:DETECTED_AT]->(c:Camera)-[:LOCATED_IN]->(l:Location)
WITH ph, COLLECT(DISTINCT c.name) AS cameras, COLLECT(DISTINCT l.name) AS locations, COUNT(DISTINCT c) AS cameraCount
WHERE cameraCount > 1
RETURN
    ph.trackId          AS trackId,
    ph.detectionCount   AS totalDetections,
    cameraCount         AS detectedByNCameras,
    cameras             AS cameraList,
    locations           AS locationList
ORDER BY cameraCount DESC;
