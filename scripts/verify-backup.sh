#!/usr/bin/env bash
# Proves a backup is usable WITHOUT touching the live site: loads it into a temporary database and counts rows.
# Usage: scripts/verify-backup.sh /path/to/db-YYYYMMDD-HHMMSS.sql.gz
source "$(dirname "$0")/_common.sh"
FILE="${1:?Usage: scripts/verify-backup.sh /path/to/db-backup.sql.gz}"
[ -f "$FILE" ] || { echo "File not found: $FILE"; exit 1; }
TMP="mbb_verify_$$"
psql_() { $COMPOSE exec -T db psql -U "$POSTGRES_USER" -v ON_ERROR_STOP=1 "$@"; }
trap 'psql_ -d postgres -c "DROP DATABASE IF EXISTS \"$TMP\" WITH (FORCE)" >/dev/null 2>&1 || true' EXIT
psql_ -d postgres -c "CREATE DATABASE \"$TMP\"" >/dev/null
gunzip -c "$FILE" | psql_ -d "$TMP" -q >/dev/null
echo "Backup loaded into a temporary database. Row counts:"
psql_ -d "$TMP" -t -A -c "select 'BuybackRequests', count(*) from \"BuybackRequests\" union all select 'QuoteSnapshots', count(*) from \"QuoteSnapshots\" union all select 'DeviceVariants', count(*) from \"DeviceVariants\" union all select 'AdminUsers', count(*) from \"AdminUsers\" union all select 'PricingRules', count(*) from \"PricingRules\""
echo "OK: this backup can be restored."
