#!/usr/bin/env bash
# Update the live site to the code in this folder: backup -> build -> restart -> health check -> smoke test.
source "$(dirname "$0")/_common.sh"

echo "==> Backing up first..."
if ! "$ROOT/scripts/backup.sh"; then
  echo "WARNING: the backup failed. Press Ctrl+C to stop, or Enter to continue anyway."
  read -r _
fi

echo "==> Remembering the current version (for rollback)..."
docker tag mbb-api:latest mbb-api:previous 2>/dev/null || true
docker tag mbb-web:latest mbb-web:previous 2>/dev/null || true

echo "==> Building and starting..."
$COMPOSE build
$COMPOSE up -d

echo "==> Waiting for the API to become healthy..."
for i in $(seq 1 40); do
  status="$(docker inspect --format '{{.State.Health.Status}}' "$($COMPOSE ps -q api)" 2>/dev/null || echo starting)"
  [ "$status" = "healthy" ] && break
  sleep 3
done
echo "API health: $status"
[ "$status" = "healthy" ] || { echo "API is not healthy. Check logs:  $COMPOSE logs --tail=100 api"; echo "To go back:  scripts/rollback.sh"; exit 1; }

"$ROOT/scripts/smoke-test.sh"
