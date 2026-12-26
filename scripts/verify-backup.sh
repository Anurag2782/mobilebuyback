#!/usr/bin/env bash
# Verify a database backup using a temporary database.
# Does not modify the live application database.

source "$(dirname "$0")/_common.sh"

FILE="${1:?Usage: scripts/verify-backup.sh /path/to/db-backup.sql.gz}"

[ -f "$FILE" ] || {
    echo "ERROR: Backup file not found: $FILE"
    exit 1
}

echo "==> Validating compressed backup..."

gzip -t "$FILE"

TMP="mbb_verify_$$"

psql_() {
    "${COMPOSE[@]}" exec -T db psql \
        -U "$POSTGRES_USER" \
        -v ON_ERROR_STOP=1 "$@"
}

cleanup() {
    echo "==> Removing temporary verification database..."
    psql_ -d postgres -c "DROP DATABASE IF EXISTS \"$TMP\" WITH (FORCE)" >/dev/null 2>&1 || true
}

trap cleanup EXIT

echo "==> Creating temporary database..."

psql_ -d postgres -c "CREATE DATABASE \"$TMP\"" >/dev/null

echo "==> Loading backup into temporary database..."

gunzip -c "$FILE" | psql_ -d "$TMP" -q >/dev/null

echo "==> Checking restored tables..."

psql_ -d "$TMP" -t -A -c "
SELECT 'BuybackRequests', count(*) FROM \"BuybackRequests\"
UNION ALL SELECT 'QuoteSnapshots', count(*) FROM \"QuoteSnapshots\"
UNION ALL SELECT 'DeviceVariants', count(*) FROM \"DeviceVariants\"
UNION ALL SELECT 'AdminUsers', count(*) FROM \"AdminUsers\"
UNION ALL SELECT 'PricingRules', count(*) FROM \"PricingRules\"
"

echo "OK: Database backup verification completed successfully."
