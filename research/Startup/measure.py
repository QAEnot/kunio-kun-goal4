"""Time an exported Windows client from process creation to the ready log line."""
import argparse
import os
from pathlib import Path
import re
import subprocess
import tempfile
import time

READY = re.compile(r"KUNIO STARTUP sceneMs=(\d+) setupMs=(\d+) finishMs=(\d+) play=(\w+)")


def run(exe, folder, env, number):
    log = folder / f"launch-{number}.log"
    show = subprocess.STARTUPINFO()
    show.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    show.wShowWindow = subprocess.SW_HIDE
    args = [exe, "--log-file", log, "--quit-after", "180", "--", "--startup-log"]
    stdout = folder / f"stdout-{number}.log"
    start = time.perf_counter()
    with stdout.open("wb") as stream, subprocess.Popen(
        args, cwd=exe.parent, env=env, startupinfo=show, stdout=stream, stderr=subprocess.STDOUT
    ) as client:
        while True:
            text = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
            match = READY.search(text) or READY.search(stdout.read_text(encoding="utf-8", errors="replace"))
            if match or client.poll() is not None:
                break
            time.sleep(.005)
        elapsed = round(1000 * (time.perf_counter() - start))
        if not match or match[4].lower() != "true" or "KUNIO VERSIONS start " in text:
            raise RuntimeError(f"Check launch, pack and redirect in {log}")
        scene, setup, finish = map(int, match.groups()[:3])
        if client.wait() != 0:
            raise RuntimeError(f"Client failed after startup, see {log}")
        lifetime = round(1000 * (time.perf_counter() - start))
        final = log.read_text(encoding="utf-8", errors="replace")
        if match[0] not in final or "KUNIO VERSIONS start " in final:
            raise RuntimeError(f"Timing mismatch or redirect, see {log}")
        print(number, elapsed, scene, setup, finish, elapsed - scene - setup - finish, lifetime, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("client", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    folder = Path(tempfile.mkdtemp(prefix="sample-", dir=args.output.resolve()))
    env = os.environ.copy()
    for name in ("APPDATA", "LOCALAPPDATA"):
        path = folder / name
        path.mkdir()
        env[name] = str(path)
    print(folder, flush=True)
    print("run externalMs sceneMs setupMs finishMs residualMs lifetimeMs", flush=True)
    for number in range(1, 5):
        run(args.client.resolve(strict=True), folder, env, number)


if __name__ == "__main__":
    main()
