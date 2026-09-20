-- Preserve legacy rows and timestamp while adding fields required by EF.
BEGIN;
ALTER TABLE detections ADD COLUMN IF NOT EXISTS event_id UUID;
ALTER TABLE detections ADD COLUMN IF NOT EXISTS ai_detected_at TIMESTAMPTZ;
ALTER TABLE detections ADD COLUMN IF NOT EXISTS received_at TIMESTAMPTZ;
ALTER TABLE detections ADD COLUMN IF NOT EXISTS saved_at TIMESTAMPTZ;
ALTER TABLE detections ADD COLUMN IF NOT EXISTS created_at TIMESTAMPTZ;
ALTER TABLE detections ADD COLUMN IF NOT EXISTS updated_at TIMESTAMPTZ;
-- Older events have no per-stage timing. Use their recorded timestamp as a
-- compatibility fallback, not as measured pipeline latency.
UPDATE detections SET event_id = COALESCE(event_id, id),
    ai_detected_at = COALESCE(ai_detected_at, timestamp),
    received_at = COALESCE(received_at, timestamp),
    saved_at = COALESCE(saved_at, timestamp),
    created_at = COALESCE(created_at, timestamp),
    updated_at = COALESCE(updated_at, timestamp)
WHERE event_id IS NULL OR ai_detected_at IS NULL OR received_at IS NULL
   OR saved_at IS NULL OR created_at IS NULL OR updated_at IS NULL;
ALTER TABLE detections ALTER COLUMN event_id SET NOT NULL;
ALTER TABLE detections ALTER COLUMN ai_detected_at SET NOT NULL;
ALTER TABLE detections ALTER COLUMN received_at SET NOT NULL;
ALTER TABLE detections ALTER COLUMN saved_at SET NOT NULL;
ALTER TABLE detections ALTER COLUMN created_at SET NOT NULL;
ALTER TABLE detections ALTER COLUMN updated_at SET NOT NULL;
CREATE INDEX IF NOT EXISTS idx_detections_ai_detected_at ON detections(ai_detected_at DESC);
COMMIT;
