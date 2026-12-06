#!/usr/bin/env python3
import json
import os
import re
import subprocess
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

BINARY = os.environ.get("ROOM_BINARY", "/srv/christmas/server/ChristmasServer.x86_64")
STATUS = os.environ.get("ROOM_STATUS", "/srv/christmas/status")
LOGS = os.environ.get("ROOM_LOGS", "/srv/christmas/logs")
MAX_ROOMS = int(os.environ.get("ROOM_MAX", "6"))
BASE_PORT = int(os.environ.get("ROOM_BASE_PORT", "7770"))
IDLE = os.environ.get("ROOM_IDLE", "90")
LISTEN = int(os.environ.get("ROOM_API_PORT", "7790"))

rooms = {}
created = {}
lock = threading.Lock()


def clean(value, limit):
    value = re.sub(r"[\x00-\x1f\x7f<>\"\\]", "", str(value or ""))
    value = re.sub(r"\s+", " ", value).strip()
    return value[:limit]


def read_status(index):
    try:
        with open(os.path.join(STATUS, f"room{index}.json"), encoding="utf-8") as handle:
            return json.load(handle)
    except (OSError, ValueError):
        return None


def listing():
    now = time.time()
    result = []
    with lock:
        items = list(rooms.items())
    for index, room in items:
        status = read_status(index) or {}
        entry = {
            "room": index,
            "name": room["name"],
            "mode": room["mode"],
            "quick": room.get("quick", False),
            "owner": room["owner"],
            "noBots": not room["bots"],
            "humans": status.get("humans", 0),
            "bots": status.get("bots", 0),
            "max": status.get("max", 6),
            "phase": status.get("phase", "Starting"),
            "round": status.get("round", 0),
            "red": status.get("red", 0),
            "blue": status.get("blue", 0),
            "updated": status.get("updated", 0),
        }
        entry["online"] = bool(status) and now - status.get("updated", 0) < 20
        result.append(entry)
    result.sort(key=lambda r: (-r["humans"], r["room"]))
    return {"rooms": result, "max": MAX_ROOMS}


def spawn(name, mode, bots, owner, quick):
    with lock:
        free = next((i for i in range(1, MAX_ROOMS + 1) if i not in rooms), None)
        if free is None:
            return None
        status_path = os.path.join(STATUS, f"room{free}.json")
        if os.path.exists(status_path):
            os.remove(status_path)
        args = [
            BINARY, "-batchmode", "-nographics", "-server",
            "-port", str(BASE_PORT + free), "-room", str(free),
            "-status", status_path,
            "-logFile", os.path.join(LOGS, f"room{free}.log"),
            "-mode", mode, "-bots", "1" if bots else "0",
            "-name", name, "-owner", owner, "-idle", IDLE,
            "-quick", "1" if quick else "0",
        ]
        process = subprocess.Popen(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, cwd=os.path.dirname(BINARY))
        rooms[free] = {"process": process, "name": name, "mode": mode, "bots": bots, "quick": quick, "owner": owner, "started": time.time()}
        return free


def reaper():
    while True:
        time.sleep(2)
        with lock:
            for index, room in list(rooms.items()):
                if room["process"].poll() is None:
                    continue
                rooms.pop(index, None)
                try:
                    os.remove(os.path.join(STATUS, f"room{index}.json"))
                except OSError:
                    pass


def allowed(address):
    now = time.time()
    with lock:
        recent = [t for t in created.get(address, []) if now - t < 60]
        if len(recent) >= 3:
            created[address] = recent
            return False
        recent.append(now)
        created[address] = recent
        return True


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def reply(self, code, payload):
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path.split("?")[0].rstrip("/") == "/api/rooms":
            self.reply(200, listing())
        else:
            self.reply(404, {"error": "not_found"})

    def do_POST(self):
        if self.path.split("?")[0].rstrip("/") != "/api/rooms":
            self.reply(404, {"error": "not_found"})
            return
        length = int(self.headers.get("Content-Length") or 0)
        if length <= 0 or length > 4096:
            self.reply(400, {"error": "bad_request"})
            return
        try:
            data = json.loads(self.rfile.read(length).decode("utf-8"))
        except ValueError:
            self.reply(400, {"error": "bad_request"})
            return
        address = (self.headers.get("X-Forwarded-For") or self.client_address[0]).split(",")[0].strip()
        if not allowed(address):
            self.reply(429, {"error": "busy"})
            return
        name = clean(data.get("name"), 32) or "Lobby"
        owner = clean(data.get("owner"), 16) or "?"
        mode = data.get("mode") if data.get("mode") in ("dm", "snow") else "gifts"
        bots = bool(data.get("bots", True))
        quick = bool(data.get("quick", False))
        index = spawn(name, mode, bots, owner, quick)
        if index is None:
            self.reply(503, {"error": "busy"})
            return
        self.reply(200, {"room": index})


if __name__ == "__main__":
    os.makedirs(STATUS, exist_ok=True)
    os.makedirs(LOGS, exist_ok=True)
    threading.Thread(target=reaper, daemon=True).start()
    ThreadingHTTPServer(("127.0.0.1", LISTEN), Handler).serve_forever()
