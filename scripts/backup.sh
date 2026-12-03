#!/usr/bin/env bash
# Backs up the database and the uploaded photos. Safe to run while the site is live. Run daily from cron.
source "$(dirname "$0")/_common.sh"
STAMP="$(date +%Y%m%d-%H%M%S)"
mkdir -p "$BACKUP_DIR"; chmod 700 "$BACKUP_DIR"
DB_FILE="$BACKUP_DIR/db-$STAMP.sql.gz"
PH_FILE="$BACKUP_DIR/uploads-$STAMP.tar.gz"

echo "==> Database dump..."
$COMPOSE exec -T db pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" --no-owner | gzip > "$DB_FILE"
gzip -t "$DB_FILE"
[ "$(gunzip -c "$DB_FILE" | wc -c)" -gt 1000 ] || { echo "ERROR: the database dump looks empty."; rm -f "$DB_FILE"; exit 1; }

echo "==> Photos..."
docker run --rm -v mbb_uploads:/data:ro -v "$BACKUP_DIR":/backup alpine tar czf "/backup/uploads-$STAMP.tar.gz" -C /data .
tar tzf "$PH_FILE" >/dev/null

chmod 600 "$DB_FILE" "$PH_FILE"
echo "==> Removing backups older than $BACKUP_KEEP_DAYS days..."
find "$BACKUP_DIR" -maxdepth 1 \( -name 'db-*.sql.gz' -o -name 'uploads-*.tar.gz' \) -mtime +"$BACKUP_KEEP_DAYS" -delete

# Off-server copy (strongly recommended). Set RCLONE_REMOTE in .env, e.g. RCLONE_REMOTE=myremote:mbb-backups
if [ -n "${RCLONE_REMOTE:-}" ]; then
  command -v rclone >/dev/null && rclone copy "$BACKUP_DIR" "$RCLONE_REMOTE" --include "*-$STAMP.*" && echo "==> Copied off-server to $RCLONE_REMOTE" \
    || echo "WARNING: off-server copy failed or rclone is not installed."
else
  echo "NOTE: RCLONE_REMOTE is not set, so these backups exist only on this server. See docs/BACKUP-RESTORE-GUIDE.md."
fi
echo "Backup done: $DB_FILE ($(du -h "$DB_FILE" | cut -f1)), $PH_FILE ($(du -h "$PH_FILE" | cut -f1))"
