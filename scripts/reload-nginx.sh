#!/usr/bin/env bash
# Validate and gracefully reload Nginx.
# Run on the Ubuntu host, not inside the Certbot container.

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

if [ ! -f .env ]; then
    echo "ERROR: .env file not found."
    exit 1
fi

COMPOSE=(docker compose -f docker-compose.prod.yml --env-file .env)

if ! "${COMPOSE[@]}" ps --status running --services | grep -qx nginx; then
    echo "Nginx is not running. Skipping reload."
    exit 0
fi

echo "Validating Nginx configuration..."
"${COMPOSE[@]}" exec -T nginx nginx -t

echo "Reloading Nginx..."
"${COMPOSE[@]}" exec -T nginx nginx -s reload

echo "Nginx reload completed successfully."
