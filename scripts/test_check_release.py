"""Run with python -m unittest discover -s scripts -p test_check_release.py."""
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
from zipfile import ZipFile

from check_release import PACKAGES, verify


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.archive = Path(temp.name) / "build.zip"
        self.files = {"BUILD-INFO.txt": b"commit   test-id\r\n"}
        for platform in ("game", "server"):
            self.files[platform + "/packs/classic/audio/t358-music.bin"] = b"fixture"
        for path, (component, entry) in PACKAGES.items():
            items = []
            for name in [entry] + (["KunioEditor.pck"] if component == "editor" else []):
                content = name.encode()
                self.files[path.split("/")[0] + "/" + name] = content
                items.append(dict(path=name, size=len(content), sha256=hashlib.sha256(content).hexdigest()))
            self.files[path] = json.dumps(dict(component=component, entry=entry, version="1.0.0",
                                              protocol=16, simulation=18, files=items)).encode()

    def check(self):
        with ZipFile(self.archive, "w") as archive:
            for path, content in self.files.items():
                archive.writestr("build/" + path, content)
        return verify(self.archive, "test-id", "1.0.0")

    def test_components(self):
        self.assertEqual(self.check(), (16, 18))

    def test_excluded_files(self):
        for path in ["game/mods/Track.NSF", "game/mods/song.m3u", "game/KunioTeamEditor.exe",
                     "tasks/notes.md", "game/../token", "server/key.txt"]:
            self.files[path] = b"external"
            with self.subTest(path=path), self.assertRaises(ValueError):
                self.check()
            del self.files[path]

    def test_corruption(self):
        for path in ["game/KunioEditor.pck", "server/packs/classic/audio/t358-music.bin", "BUILD-INFO.txt"]:
            original = self.files[path]
            self.files[path] = b"x" * len(original)
            with self.subTest(path=path), self.assertRaises(ValueError):
                self.check()
            self.files[path] = original

    def test_editor_must_be_separate(self):
        path = "game/manifest.json"
        client = json.loads(self.files[path])
        client["files"].extend(json.loads(self.files["game/manifest.editor.json"])["files"])
        self.files[path] = json.dumps(client).encode()
        with self.assertRaises(ValueError):
            self.check()
