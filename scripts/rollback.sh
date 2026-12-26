#!/usr/bin/env bash
# Restore the previous API and frontend images.
# NOTE: This does NOT undo database migrations.
# See docs/BACKUP-RESTORE-GUIDE.md before restoring database backups.

source "$(dirname "$0")/_common.sh"

echo "==> Checking previous images..."

docker image inspect mbb-api:previous >/dev/null 2>&1 || {
    echo "ERROR: Previous API image not found."
    exit 1
}

docker image inspect mbb-web:previous >/dev/null 2>&1 || {
    echo "ERROR: Previous frontend image not found."
    exit 1
}

echo "==> Restoring previous image tags..."

docker tag mbb-api:previous mbb-api:latest
docker tag mbb-web:previous mbb-web:latest

echo "==> Restarting API and frontend..."

"${COMPOSE[@]}" up -d --no-build api nginx

echo "==> Checking API health..."

API_ID="$("${COMPOSE[@]}" ps -q api)"

if [ -z "$API_ID" ]; then
    echo "ERROR: API container not found after rollback."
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
    echo "ERROR: API health check failed after rollback."
    "${COMPOSE[@]}" logs --tail=100 api
    exit 1
fi

echo "Rollback completed. API is healthy."
echo "Run scripts/smoke-test.sh to verify the website."
