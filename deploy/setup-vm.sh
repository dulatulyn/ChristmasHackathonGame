#!/usr/bin/env bash
set -euo pipefail

DOMAIN="${1:-}"
if [ -z "$DOMAIN" ]; then
  IP="$(curl -s https://api.ipify.org)"
  DOMAIN="${IP}.sslip.io"
fi

sudo apt-get update
sudo apt-get install -y debian-keyring debian-archive-keyring apt-transport-https curl rsync
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | sudo gpg --dearmor --yes -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' | sudo tee /etc/apt/sources.list.d/caddy-stable.list >/dev/null
sudo apt-get update
sudo apt-get install -y caddy

sudo mkdir -p /srv/christmas/web /srv/christmas/server
sudo chown -R "$USER":"$USER" /srv/christmas

sed "s/__DOMAIN__/${DOMAIN}/g" "$(dirname "$0")/Caddyfile" | sudo tee /etc/caddy/Caddyfile >/dev/null
sed "s/__USER__/${USER}/g" "$(dirname "$0")/christmas-server.service" | sudo tee /etc/systemd/system/christmas-server.service >/dev/null

sudo systemctl daemon-reload
sudo systemctl enable christmas-server
sudo systemctl restart caddy

echo "Ready: https://${DOMAIN}"
