#!/usr/bin/env bash
set -euo pipefail

TARGET="${1:?usage: deploy/deploy.sh user@vm-ip}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"

rsync -az --delete "$ROOT/Builds/WebGL/" "$TARGET:/srv/christmas/web/"
rsync -az --delete "$ROOT/Builds/Server/" "$TARGET:/srv/christmas/server/"
ssh "$TARGET" "chmod +x /srv/christmas/server/ChristmasServer.x86_64 && sudo systemctl restart christmas-server && systemctl --no-pager status christmas-server | head -5"
