#!/usr/bin/env bash
# DESTRUCTIVE: replaces the live database (and optionally the photos) with a backup. The site is offline while it runs.
# Usage: scripts/restore.sh db-YYYYMMDD-HHMMSS.sql.gz [uploads-YYYYMMDD-HHMMSS.tar.gz]
source "$(dirname "$0")/_common.sh"
DB_FILE="${1:?Usage: scripts/restore.sh <db-backup.sql.gz> [uploads-backup.tar.gz]}"
PH_FILE="${2:-}"
[ -f "$DB_FILE" ] || { echo "File not found: $DB_FILE"; exit 1; }
echo "This will ERASE the current database '$POSTGRES_DB' and replace it with $DB_FILE."
read -r -p "Type RESTORE to continue: " answer; [ "$answer" = "RESTORE" ] || { echo "Cancelled."; exit 1; }

echo "==> Taking a safety backup of the current state first..."
"$ROOT/scripts/backup.sh" || true
echo "==> Stopping the API..."
$COMPOSE stop api
psql_() { $COMPOSE exec -T db psql -U "$POSTGRES_USER" -v ON_ERROR_STOP=1 "$@"; }
echo "==> Recreating the database..."
psql_ -d postgres -c "DROP DATABASE IF EXISTS \"$POSTGRES_DB\" WITH (FORCE)"
psql_ -d postgres -c "CREATE DATABASE \"$POSTGRES_DB\""
echo "==> Loading the backup..."
gunzip -c "$DB_FILE" | psql_ -d "$POSTGRES_DB" -q >/dev/null
if [ -n "$PH_FILE" ]; then
  echo "==> Restoring photos..."
  docker run --rm -v mbb_uploads:/data -v "$(dirname "$(realpath "$PH_FILE")")":/backup alpine \
    sh -c "rm -rf /data/* /data/.[!.]* 2>/dev/null; tar xzf /backup/$(basename "$PH_FILE") -C /data && chown -R 1654:1654 /data"
fi
echo "==> Starting the API..."
$COMPOSE up -d api
sleep 15
psql_ -d "$POSTGRES_DB" -t -A -c "select count(*) || ' buyback requests restored' from \"BuybackRequests\""
echo "Restore finished. Run scripts/smoke-test.sh and check the admin dashboard."
