#!/usr/bin/env bash
set -euo pipefail

TARGET="${1:?usage: deploy/deploy.sh user@vm-ip [ssh options]}"
shift || true
ROOT="$(cd "$(dirname "$0")/.." && pwd)"

chmod -R a+rX "$ROOT/Builds/WebGL" "$ROOT/Builds/Server"
rsync -az --delete -e "ssh $*" "$ROOT/Builds/WebGL/" "$TARGET:/srv/christmas/web/"
rsync -az --delete -e "ssh $*" "$ROOT/Builds/Server/" "$TARGET:/srv/christmas/server/"
rsync -az -e "ssh $*" "$ROOT/deploy/rooms.py" "$TARGET:/srv/christmas/rooms.py"
ssh "$@" "$TARGET" "chmod -R a+rX /srv/christmas/web /srv/christmas/server && chmod +x /srv/christmas/server/ChristmasServer.x86_64 && sudo systemctl restart christmas-rooms && sleep 2 && systemctl --no-pager is-active christmas-rooms && curl -s 127.0.0.1:7790/api/rooms"
