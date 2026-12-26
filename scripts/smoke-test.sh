#!/usr/bin/env bash
# Smoke tests for staging (HTTP) and production (HTTPS).
# Usage: scripts/smoke-test.sh [domain] [http|https]
# SMOKE_TEST_SCHEME in .env selects the default mode.

source "$(dirname "$0")/_common.sh"

D="${1:-${DOMAIN:?DOMAIN is not set in .env}}"
SCHEME="${2:-${SMOKE_TEST_SCHEME:-https}}"

if [ "$SCHEME" != "http" ] && [ "$SCHEME" != "https" ]; then
    echo "ERROR: Scheme must be http or https."
    exit 1
fi

BASE="$SCHEME://$D"
FAIL=0

ok()  { echo "  PASS  $1"; }
bad() { echo "  FAIL  $1"; FAIL=1; }

code() {
    curl -s -o /dev/null -w '%{http_code}' --max-time 15 "$@"
}

echo "Smoke test for $BASE"

if [ "$SCHEME" = "https" ]; then
    [ "$(code "http://$D/")" = "301" ] &&
        ok "HTTP redirects to HTTPS" || bad "HTTP redirects to HTTPS"
fi

[ "$(code "$BASE/")" = "200" ] &&
    ok "Website loads" || bad "Website loads"

curl -fsS --max-time 15 "$BASE/" | grep -q "<app-root" &&
    ok "Website is the Angular app" || bad "Website is the Angular app"

[ "$(code "$BASE/some/deep/link")" = "200" ] &&
    ok "Deep links work" || bad "Deep links work"

[ "$(code "$BASE/api/health")" = "200" ] &&
    ok "API health" || bad "API health"

[ "$(code "$BASE/api/health/ready")" = "200" ] &&
    ok "API can reach the database" || bad "API can reach the database"

curl -fsS --max-time 15 "$BASE/api/brands" | grep -q '^\[' &&
    ok "Public API returns data" || bad "Public API returns data"

[ "$(code "$BASE/api/admin/dashboard")" = "401" ] &&
    ok "Admin API refuses anonymous callers" || bad "Admin API refuses anonymous callers"

H="$(curl -sI --max-time 15 "$BASE/")"

for h in x-content-type-options content-security-policy x-frame-options; do
    echo "$H" | grep -qi "^$h:" &&
        ok "Header $h" || bad "Header $h"
done

if [ "$SCHEME" = "https" ]; then
    echo "$H" | grep -qi "^strict-transport-security:" &&
        ok "Header strict-transport-security" || bad "Header strict-transport-security"
fi

echo "$H" | grep -qi "^server: nginx/" &&
    bad "Nginx exposes its version" || ok "Nginx hides its version"

for port in 5432 8080; do
    timeout 4 bash -c "</dev/tcp/$D/$port" 2>/dev/null &&
        bad "Port $port is reachable externally" ||
        ok "Port $port is not reachable externally"
done

if [ "$SCHEME" = "https" ]; then
    EXP="$(echo | openssl s_client -servername "$D" -connect "$D:443" 2>/dev/null |
        openssl x509 -noout -enddate 2>/dev/null | cut -d= -f2)"

    if [ -n "$EXP" ]; then
        DAYS=$(( ($(date -d "$EXP" +%s) - $(date +%s)) / 86400 ))
        [ "$DAYS" -gt 14 ] &&
            ok "Certificate valid for $DAYS more days" ||
            bad "Certificate expires in $DAYS days"
    else
        bad "Could not read the SSL certificate"
    fi
fi

echo
if [ "$FAIL" -eq 0 ]; then
    echo "ALL CHECKS PASSED"
else
    echo "SOME CHECKS FAILED"
    exit 1
fi
