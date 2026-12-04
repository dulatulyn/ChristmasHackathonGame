#!/usr/bin/env bash
set -euo pipefail

TARGET="${1:?usage: deploy/deploy.sh user@vm-ip}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"

chmod -R a+rX "$ROOT/Builds/WebGL" "$ROOT/Builds/Server"
rsync -az --delete --chmod=Da+rx,Fa+r "$ROOT/Builds/WebGL/" "$TARGET:/srv/christmas/web/"
rsync -az --delete --chmod=Da+rx,Fa+r "$ROOT/Builds/Server/" "$TARGET:/srv/christmas/server/"
ssh "$TARGET" "chmod -R a+rX /srv/christmas/web /srv/christmas/server && chmod +x /srv/christmas/server/ChristmasServer.x86_64 && sudo systemctl restart christmas-room@1 christmas-room@2 christmas-room@3 christmas-room@4 && sleep 4 && ls -la /srv/christmas/status && systemctl --no-pager is-active christmas-room@1 christmas-room@2 christmas-room@3 christmas-room@4"
