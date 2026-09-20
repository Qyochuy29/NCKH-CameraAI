-- Align legacy SQL-initialized authentication tables with the EF model.
-- Safe to rerun; IP values are preserved as text, no rows are removed.
BEGIN;
ALTER TABLE refresh_tokens ADD COLUMN IF NOT EXISTS updated_at TIMESTAMPTZ;
UPDATE refresh_tokens SET updated_at = created_at WHERE updated_at IS NULL;
ALTER TABLE refresh_tokens ALTER COLUMN updated_at SET DEFAULT NOW();
ALTER TABLE refresh_tokens ALTER COLUMN updated_at SET NOT NULL;
ALTER TABLE refresh_tokens ALTER COLUMN created_by_ip TYPE VARCHAR(50) USING created_by_ip::text;
ALTER TABLE audit_logs ALTER COLUMN ip_address TYPE VARCHAR(50) USING ip_address::text;
COMMIT;
