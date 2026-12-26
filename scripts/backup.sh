#!/usr/bin/env bash
# Back up the database and uploaded photos.
# Creates temporary files first and publishes them only after validation.

source "$(dirname "$0")/_common.sh"

STAMP="$(date +%Y%m%d-%H%M%S)"

mkdir -p "$BACKUP_DIR"
chmod 700 "$BACKUP_DIR"

DB_FILE="$BACKUP_DIR/db-$STAMP.sql.gz"
PH_FILE="$BACKUP_DIR/uploads-$STAMP.tar.gz"

DB_TMP=""
PH_TMP=""

cleanup() {
    [ -z "$DB_TMP" ] || rm -f "$DB_TMP"
    [ -z "$PH_TMP" ] || rm -f "$PH_TMP"
}

trap cleanup EXIT

DB_TMP="$(mktemp "$BACKUP_DIR/.db-$STAMP.XXXXXX")"
PH_TMP="$(mktemp "$BACKUP_DIR/.uploads-$STAMP.XXXXXX")"

echo "==> Database dump..."

"${COMPOSE[@]}" exec -T db pg_dump \
    -U "$POSTGRES_USER" \
    -d "$POSTGRES_DB" \
    --no-owner | gzip > "$DB_TMP"

gzip -t "$DB_TMP"

[ "$(gunzip -c "$DB_TMP" | wc -c)" -gt 1000 ] || {
    echo "ERROR: Database dump looks empty."
    exit 1
}

echo "==> Photos..."

docker run --rm \
    -v mbb_uploads:/data:ro \
    -v "$BACKUP_DIR":/backup \
    alpine tar czf "/backup/$(basename "$PH_TMP")" -C /data .

tar tzf "$PH_TMP" >/dev/null

echo "==> Publishing validated backup files..."

chmod 600 "$DB_TMP" "$PH_TMP"

mv "$DB_TMP" "$DB_FILE"
DB_TMP=""

mv "$PH_TMP" "$PH_FILE"
PH_TMP=""

if [ -n "${RCLONE_REMOTE:-}" ]; then
    command -v rclone >/dev/null || {
        echo "ERROR: RCLONE_REMOTE is configured but rclone is not installed."
        exit 1
    }

    echo "==> Uploading database backup off-server..."
    rclone copy "$DB_FILE" "$RCLONE_REMOTE"

    echo "==> Uploading photos backup off-server..."
    rclone copy "$PH_FILE" "$RCLONE_REMOTE"

    echo "==> Off-server backup completed."
else
    echo "WARNING: RCLONE_REMOTE is not configured."
    echo "Backups exist only on this server."
fi

echo "==> Removing old backups..."

find "$BACKUP_DIR" -maxdepth 1 \
    \( -name 'db-*.sql.gz' -o -name 'uploads-*.tar.gz' \) \
    -mtime +"$BACKUP_KEEP_DAYS" -delete

echo
echo "Backup completed successfully."
echo "Database: $DB_FILE"
echo "Photos:   $PH_FILE"
