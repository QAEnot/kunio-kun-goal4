"""Check the exact ZIP before publishing, without extracting it or running its binaries."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import subprocess
from zipfile import ZipFile

PACKAGES = {
    "game/manifest.json": ("client", "Kunio.exe"),
    "game/manifest.editor.json": ("editor", "KunioEditor.exe"),
    "server/manifest.server-windows-x64.json": ("server-windows-x64", "Kunio.Game.Server.exe"),
    "server/manifest.server-linux-x64.json": ("server-linux-x64", "linux/Kunio.Game.Server"),
}
EXTERNAL = {".nsf", ".nsfe", ".m3u", ".m3u8", ".ogg", ".mp3", ".flac", ".wav"}
EXCLUDED = {"tracks.json", "kuniomusic", "kunioteameditor.exe", "kunioteameditor.pck",
            "tasks", "agents.md", "tasks.md", ".git", ".codex", ".claude", "key.txt", "admin-token.txt"}


def digest(stream):
    sha = hashlib.sha256()
    for chunk in iter(lambda: stream.read(1024 * 1024), b""):
        sha.update(chunk)
    return sha.hexdigest()


def verify(archive, commit, version):
    root = archive.stem + "/"
    with ZipFile(archive) as z:
        names = set()
        for name in z.namelist():
            path = PurePosixPath(name.lower())
            if (not name.startswith(root) or "\\" in name or ".." in path.parts or
                    set(path.parts) & EXCLUDED or name.lower() in names or
                    path.suffix in EXTERNAL | {".nes", ".key", ".pfx", ".pem"}):
                raise ValueError(f"Unexpected archive entry: {name}")
            names.add(name.lower())

        info = z.read(root + "BUILD-INFO.txt").decode("ascii").splitlines()
        if not any(line.split() == ["commit", commit] for line in info):
            raise ValueError("Build commit differs from the release checkout")
        music = "packs/classic/audio/t358-music.bin"
        track = z.read(root + "game/" + music)
        if not track or track != z.read(root + "server/" + music):
            raise ValueError("Missing or inconsistent T358 music")

        versions = set()
        packages = {}
        for file, (component, entry) in PACKAGES.items():
            manifest = json.loads(z.read(root + file))
            if (manifest["component"], manifest["entry"], manifest["version"]) != (component, entry, version):
                raise ValueError(f"Unexpected component, entry point or version in {file}")
            versions.add((manifest["protocol"], manifest["simulation"]))
            paths = set()
            prefix = root + file.split("/")[0] + "/"
            for item in manifest["files"]:
                path = item["path"]
                member = z.getinfo(prefix + path)
                with z.open(member) as stream:
                    if (path.casefold() in paths or member.file_size != item["size"] or
                            digest(stream) != item["sha256"]):
                        raise ValueError(f"Duplicate or corrupt file: {member.filename}")
                paths.add(path.casefold())
            if entry.casefold() not in paths:
                raise ValueError(f"Missing executable in {file}")
            packages[component] = paths

        if len(versions) != 1:
            raise ValueError("Inconsistent protocol or simulation versions")
        if (packages["editor"] != {"kunioeditor.exe", "kunioeditor.pck"} or
                packages["editor"] & packages["client"]):
            raise ValueError("Invalid editor package")
        bad = z.testzip()
        if bad:
            raise ValueError(f"Corrupt ZIP member: {bad}")
        return versions.pop()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("version", help="Game version without v")
    args = parser.parse_args()
    head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=Path(__file__).parent, text=True).strip()
    protocol, simulation = verify(args.archive, head, args.version)
    print(f"Verified {args.version}, protocol {protocol}, simulation {simulation}, T358 audio, four packages")
    with args.archive.open("rb") as stream:
        print(digest(stream), args.archive.name)
