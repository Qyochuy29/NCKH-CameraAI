#!/bin/bash
# =============================================================================
# AI-CAMERA-SYSTEM - PostgreSQL Backup Script
# =============================================================================
# Run this script via cron to automate database backups.
# Example cron entry (runs every day at 2 AM):
# 0 2 * * * /path/to/ai-camera-system/scripts/backup.sh
# =============================================================================

# Set variables
BACKUP_DIR="$(pwd)/backups"
DATE=$(date +"%Y-%m-%d_%H-%M-%S")
DB_CONTAINER="acs_postgres"
DB_USER="ai_camera_user"
DB_NAME="ai_camera_db"

# Create backup directory if it doesn't exist
mkdir -p "$BACKUP_DIR"

BACKUP_FILE="$BACKUP_DIR/db_backup_$DATE.sql.gz"

echo "Starting backup of database '$DB_NAME' from container '$DB_CONTAINER'..."

# Execute pg_dump inside the container and compress it
docker exec "$DB_CONTAINER" pg_dump -U "$DB_USER" -d "$DB_NAME" | gzip > "$BACKUP_FILE"

if [ $? -eq 0 ]; then
    echo "Backup successfully completed: $BACKUP_FILE"
    
    # Optional: Delete backups older than 30 days
    find "$BACKUP_DIR" -type f -name "*.sql.gz" -mtime +30 -exec rm {} \;
    echo "Old backups cleaned up."
else
    echo "Error: Backup failed!"
    rm -f "$BACKUP_FILE"
    exit 1
fi
