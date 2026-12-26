#!/usr/bin/env bash
# DESTRUCTIVE: Replaces the live database and optionally uploaded photos.
# Usage: scripts/restore.sh db-backup.sql.gz [uploads-backup.tar.gz]

source "$(dirname "$0")/_common.sh"

DB_FILE="${1:?Usage: scripts/restore.sh <db-backup.sql.gz> [uploads-backup.tar.gz]}"
PH_FILE="${2:-}"

[ -f "$DB_FILE" ] || {
    echo "ERROR: Database backup not found: $DB_FILE"
    exit 1
}

DB_FILE="$(realpath "$DB_FILE")"

if [ -n "$PH_FILE" ]; then
    [ -f "$PH_FILE" ] || {
        echo "ERROR: Photo backup not found: $PH_FILE"
        exit 1
    }
    PH_FILE="$(realpath "$PH_FILE")"
fi

echo "==> Validating database backup..."
gzip -t "$DB_FILE"

echo "==> Testing database backup restoration..."
"$ROOT/scripts/verify-backup.sh" "$DB_FILE"

if [ -n "$PH_FILE" ]; then
    echo "==> Validating photo backup..."

    if ! tar -tzf "$PH_FILE" | awk '
        /^\// { exit 1 }
        {
            count = split($0, parts, "/")
            for (i = 1; i <= count; i++) {
                if (parts[i] == "..") exit 1
            }
        }
    '; then
        echo "ERROR: Photo backup contains invalid or unsafe paths."
        exit 1
    fi
fi

echo
echo "WARNING: THIS OPERATION IS DESTRUCTIVE."
echo "Database to replace: $POSTGRES_DB"
echo "Database backup: $DB_FILE"

if [ -n "$PH_FILE" ]; then
    echo "Photo backup: $PH_FILE"
else
    echo "WARNING: Existing uploaded photos will NOT be changed."
fi

echo
read -r -p "Type RESTORE to continue: " answer

[ "$answer" = "RESTORE" ] || {
    echo "Cancelled. Nothing was changed."
    exit 1
}

echo "==> Taking mandatory safety backup..."

if ! "$ROOT/scripts/backup.sh"; then
    echo "ERROR: Safety backup failed. Restore cancelled."
    exit 1
fi

psql_() {
    "${COMPOSE[@]}" exec -T db psql \
        -U "$POSTGRES_USER" \
        -v ON_ERROR_STOP=1 "$@"
}

echo "==> Stopping API..."
"${COMPOSE[@]}" stop api

echo "==> Recreating database..."

psql_ -d postgres -c "DROP DATABASE IF EXISTS \"$POSTGRES_DB\" WITH (FORCE)"
psql_ -d postgres -c "CREATE DATABASE \"$POSTGRES_DB\""

echo "==> Loading database backup..."

gunzip -c "$DB_FILE" | psql_ -d "$POSTGRES_DB" -q >/dev/null

if [ -n "$PH_FILE" ]; then
    echo "==> Restoring uploaded photos..."

    docker run --rm \
        -v mbb_uploads:/data \
        -v "$PH_FILE":/backup/photos.tar.gz:ro \
        alpine sh -ec '
            find /data -mindepth 1 -maxdepth 1 -exec rm -rf -- {} +
            tar xzf /backup/photos.tar.gz -C /data
            chown -R 1654:1654 /data
        '
fi

echo "==> Starting API..."

"${COMPOSE[@]}" up -d api

echo "==> Waiting for API health..."

API_ID="$("${COMPOSE[@]}" ps -q api)"

if [ -z "$API_ID" ]; then
    echo "ERROR: API container was not created after restore."
    "${COMPOSE[@]}" logs --tail=100 api
    exit 1
fi

status="starting"

for i in $(seq 1 40); do
    status="$(docker inspect --format '{{.State.Health.Status}}' "$API_ID" 2>/dev/null || echo starting)"
    [ "$status" = "healthy" ] && break
    [ "$status" = "unhealthy" ] && break
    sleep 3
done

if [ "$status" != "healthy" ]; then
    echo "ERROR: API did not become healthy after restore."
    "${COMPOSE[@]}" logs --tail=100 api
    echo "API has not been verified. Investigate before reopening the site."
    exit 1
fi

echo "==> Checking restored data..."

psql_ -d "$POSTGRES_DB" -t -A -c \
    "select count(*) || ' buyback requests restored' from \"BuybackRequests\""

echo "Restore completed. Run smoke tests and verify the admin dashboard."
