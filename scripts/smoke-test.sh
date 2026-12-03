#!/usr/bin/env bash
# Quick production checks. Usage: scripts/smoke-test.sh [domain]     (default: DOMAIN from .env)
DOMAIN_ARG="${1:-}"
if [ -z "$DOMAIN_ARG" ]; then source "$(dirname "$0")/_common.sh"; DOMAIN_ARG="$DOMAIN"; fi
D="$DOMAIN_ARG"; FAIL=0
ok()   { echo "  PASS  $1"; }
bad()  { echo "  FAIL  $1"; FAIL=1; }
check() { local name="$1"; shift; if "$@" >/dev/null 2>&1; then ok "$name"; else bad "$name"; fi; }
code() { curl -s -o /dev/null -w '%{http_code}' --max-time 15 "$@"; }

echo "Smoke test for https://$D"
[ "$(code "http://$D/")" = "301" ] && ok "HTTP redirects to HTTPS" || bad "HTTP redirects to HTTPS"
[ "$(code "https://$D/")" = "200" ] && ok "Website loads" || bad "Website loads"
curl -s --max-time 15 "https://$D/" | grep -q "<app-root" && ok "Website is the Angular app" || bad "Website is the Angular app"
[ "$(code "https://$D/some/deep/link")" = "200" ] && ok "Deep links work (SPA fallback)" || bad "Deep links work (SPA fallback)"
[ "$(code "https://$D/api/health")" = "200" ] && ok "API health" || bad "API health"
[ "$(code "https://$D/api/health/ready")" = "200" ] && ok "API can reach the database" || bad "API can reach the database"
curl -s --max-time 15 "https://$D/api/brands" | grep -q '^\[' && ok "Public API returns data" || bad "Public API returns data"
[ "$(code "https://$D/api/admin/dashboard")" = "401" ] && ok "Admin API refuses anonymous callers" || bad "Admin API refuses anonymous callers"
H="$(curl -sI --max-time 15 "https://$D/")"
for h in strict-transport-security x-content-type-options content-security-policy x-frame-options; do
  echo "$H" | grep -qi "^$h:" && ok "Header $h" || bad "Header $h"
done
echo "$H" | grep -qi "^server: nginx/" && bad "Nginx hides its version" || ok "Nginx hides its version"
for port in 5432 8080; do
  timeout 4 bash -c "</dev/tcp/$D/$port" 2>/dev/null && bad "Port $port is NOT reachable from outside" || ok "Port $port is not reachable from outside"
done
EXP="$(echo | openssl s_client -servername "$D" -connect "$D:443" 2>/dev/null | openssl x509 -noout -enddate 2>/dev/null | cut -d= -f2)"
if [ -n "$EXP" ]; then
  DAYS=$(( ( $(date -d "$EXP" +%s) - $(date +%s) ) / 86400 ))
  [ "$DAYS" -gt 14 ] && ok "Certificate valid for $DAYS more days" || bad "Certificate expires in $DAYS days"
else bad "Could not read the certificate"; fi
echo; [ $FAIL -eq 0 ] && echo "ALL CHECKS PASSED" || { echo "SOME CHECKS FAILED"; exit 1; }
