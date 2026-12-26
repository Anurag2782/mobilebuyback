#!/usr/bin/env bash
# Safe deployment: backup -> preserve current images -> build -> restart -> health check -> smoke test.

source "$(dirname "$0")/_common.sh"

echo "==> Checking current images..."

docker image inspect mbb-api:latest >/dev/null 2>&1 || {
    echo "ERROR: Current API image is missing. Cannot create rollback point."
    exit 1
}

docker image inspect mbb-web:latest >/dev/null 2>&1 || {
    echo "ERROR: Current frontend image is missing. Cannot create rollback point."
    exit 1
}

echo "==> Taking mandatory backup..."

if ! "$ROOT/scripts/backup.sh"; then
    echo "ERROR: Backup failed. Deployment cancelled."
    exit 1
fi

echo "==> Preserving current images for rollback..."

docker tag mbb-api:latest mbb-api:previous
docker tag mbb-web:latest mbb-web:previous

echo "==> Building API and frontend..."

"${COMPOSE[@]}" build api nginx

echo "==> Starting updated services..."

"${COMPOSE[@]}" up -d

echo "==> Waiting for API health..."

API_ID="$("${COMPOSE[@]}" ps -q api)"

if [ -z "$API_ID" ]; then
    echo "ERROR: API container not found."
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

echo "API health: $status"

if [ "$status" != "healthy" ]; then
    echo "ERROR: API is not healthy."
    "${COMPOSE[@]}" logs --tail=100 api
    echo "Rollback command: scripts/rollback.sh"
    exit 1
fi

echo "==> Running smoke tests..."

if ! "$ROOT/scripts/smoke-test.sh"; then
    echo "ERROR: Smoke tests failed."
    echo "Previous images are preserved."
    echo "To roll back, run: scripts/rollback.sh"
    exit 1
fi

echo "Deployment completed successfully."
