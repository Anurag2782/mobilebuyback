#!/usr/bin/env bash
# One-time HTTPS setup. Run AFTER your domain's DNS A record points to this server.
# 1. Starts Nginx with HTTP configuration.
# 2. Requests a Let's Encrypt certificate.
# 3. Switches Nginx to HTTPS configuration.

source "$(dirname "$0")/_common.sh"

: "${DOMAIN:?DOMAIN is not set in .env}"
: "${LETSENCRYPT_EMAIL:?LETSENCRYPT_EMAIL is not set in .env}"

mkdir -p deploy/nginx/active

cp deploy/nginx/site-http.conf.template deploy/nginx/active/default.conf.template

echo "==> Starting database, API and Nginx (HTTP only)..."

"${COMPOSE[@]}" up -d --build db api nginx

echo "==> Requesting a certificate for $DOMAIN ..."

"${COMPOSE[@]}" run --rm --entrypoint certbot certbot certonly \
    --webroot -w /var/www/certbot \
    -d "$DOMAIN" \
    --email "$LETSENCRYPT_EMAIL" \
    --agree-tos \
    --no-eff-email \
    --non-interactive

echo "==> Switching Nginx to HTTPS..."

cp deploy/nginx/site-https.conf.template deploy/nginx/active/default.conf.template

"${COMPOSE[@]}" up -d --force-recreate nginx

"${COMPOSE[@]}" up -d certbot

echo "Done. Open https://$DOMAIN and run scripts/smoke-test.sh"
