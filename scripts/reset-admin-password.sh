#!/usr/bin/env bash
# Reset an admin password locally on the server.
# Usage: scripts/reset-admin-password.sh [admin-email]

source "$(dirname "$0")/_common.sh"

EMAIL="${1:-${ADMIN_SEED_EMAIL:-}}"

[ -n "$EMAIL" ] || {
    echo "Usage: $0 admin@email"
    exit 1
}

read -r -s -p "New password for $EMAIL (10+ characters, with a letter and a number): " P1
echo

read -r -s -p "Repeat the new password: " P2
echo

if [ "${#P1}" -lt 10 ] || ! [[ "$P1" =~ [[:alpha:]] ]] || ! [[ "$P1" =~ [[:digit:]] ]]; then
    echo "Password must be at least 10 characters and include a letter and a number."
    exit 1
fi

[ "$P1" = "$P2" ] || {
    echo "The two passwords are different. Nothing was changed."
    exit 1
}

export NEW_ADMIN_PASSWORD="$P1"

"${COMPOSE[@]}" run --rm -e NEW_ADMIN_PASSWORD api --reset-admin-password "$EMAIL"

unset NEW_ADMIN_PASSWORD P1 P2

echo "Admin password reset command completed."
