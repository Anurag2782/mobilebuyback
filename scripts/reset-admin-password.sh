#!/usr/bin/env bash
# Forgot the admin password? Run this ON THE SERVER (it needs server access, so strangers cannot use it).
# Usage: scripts/reset-admin-password.sh [admin-email]      (default: ADMIN_SEED_EMAIL from .env)
source "$(dirname "$0")/_common.sh"
EMAIL="${1:-${ADMIN_SEED_EMAIL:-}}"
[ -n "$EMAIL" ] || { echo "Usage: $0 admin@email"; exit 1; }
read -r -s -p "New password for $EMAIL (10+ characters, with a letter and a number): " P1; echo
read -r -s -p "Repeat the new password: " P2; echo
[ "$P1" = "$P2" ] || { echo "The two passwords are different. Nothing was changed."; exit 1; }
export NEW_ADMIN_PASSWORD="$P1"
$COMPOSE run --rm -e NEW_ADMIN_PASSWORD api --reset-admin-password "$EMAIL"
