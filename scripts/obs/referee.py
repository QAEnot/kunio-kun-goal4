"""Serve only the scoreboard and the current match to a local OBS browser source."""
import argparse
import os
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit


def default_folder():
    if sys.platform == "win32":
        base = Path(os.environ["APPDATA"]) / "Godot"
    elif sys.platform == "darwin":
        base = Path.home() / "Library/Application Support/Godot"
    else:
        base = Path(os.environ.get("XDG_DATA_HOME", Path.home() / ".local/share")) / "godot"
    return base / "app_userdata/Kunio Soccer/referee"


def handler(root):
    page = Path(__file__).with_name("overlay.html").read_bytes()
    snapshot = root / "current.json"

    class Overlay(BaseHTTPRequestHandler):
        def do_GET(self):
            path = urlsplit(self.path).path
            if path == "/":
                body, content_type = page, "text/html; charset=utf-8"
            elif path == "/current.json":
                try:
                    body = snapshot.read_bytes()
                except OSError:
                    self.send_error(503, "Waiting for a match")
                    return
                content_type = "application/json"
            else:
                self.send_error(404)
                return
            self.send_response(200)
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.end_headers()
            self.wfile.write(body)

        def log_message(self, *args):
            pass

    return Overlay


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", nargs="?", type=Path, default=default_folder())
    parser.add_argument("--port", type=int, default=8765)
    args = parser.parse_args()
    with ThreadingHTTPServer(("127.0.0.1", args.port), handler(args.folder)) as http:
        print(f"Reading {args.folder / 'current.json'}")
        print(f"OBS (1080 x 540)   http://127.0.0.1:{http.server_port}/")
        try:
            http.serve_forever()
        except KeyboardInterrupt:
            pass
