#!/usr/bin/env bash
# Shared helpers. Sourced by the other scripts.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

[ -f .env ] || {
    echo "ERROR: $ROOT/.env is missing. Copy .env.example to .env and fill it in."
    exit 1
}

set -a
source .env
set +a

COMPOSE=(docker compose -f docker-compose.prod.yml --env-file .env)

BACKUP_DIR="${BACKUP_DIR:-$HOME/backups}"
BACKUP_KEEP_DAYS="${BACKUP_KEEP_DAYS:-14}"
