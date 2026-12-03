#!/usr/bin/env bash
# Go back to the version that was live before the last deploy.
# NOTE: this does NOT undo database changes. If the last deploy added database migrations, restore a backup instead
# (see docs/BACKUP-RESTORE-GUIDE.md).
source "$(dirname "$0")/_common.sh"
docker image inspect mbb-api:previous >/dev/null 2>&1 || { echo "No previous version found."; exit 1; }
docker tag mbb-api:previous mbb-api:latest
docker tag mbb-web:previous mbb-web:latest
$COMPOSE up -d --no-build api nginx
echo "Rolled back. Check the site, then run scripts/smoke-test.sh"
