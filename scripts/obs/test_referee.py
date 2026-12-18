import csv
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from threading import Thread
import unittest
from urllib.error import HTTPError
from urllib.request import build_opener, ProxyHandler

from export import export
from referee import handler, ThreadingHTTPServer


class RefereeToolsTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)

    def test_only_overlay_and_snapshot_are_served(self):
        (self.root / "current.json").write_text("{}")
        (self.root / "events.jsonl").write_text("private")
        get = build_opener(ProxyHandler({})).open
        with ThreadingHTTPServer(("127.0.0.1", 0), handler(self.root)) as server:
            base = f"http://127.0.0.1:{server.server_port}"
            worker = Thread(target=server.serve_forever)
            worker.start()
            try:
                with get(base + "/?view=score", timeout=3) as response:
                    self.assertIn(b"current.json", response.read())
                with get(base + "/current.json", timeout=3) as response:
                    self.assertEqual(response.read(), b"{}")
                with self.assertRaises(HTTPError) as err:
                    get(base + "/events.jsonl", timeout=3)
                err.exception.close()
                self.assertEqual(err.exception.code, 404)
            finally:
                server.shutdown()
                worker.join()

    def test_series_uses_logical_team_and_excludes_aborts(self):
        for i, (series, status) in enumerate([("a", "finished"), ("a", "finished"),
                                                ("a", "aborted"), ("b", "finished")]):
            folder = self.root / series / str(i)
            folder.mkdir(parents=True)
            side = i % 2
            teams = [{}, {}]
            teams[side] = dict(team=1, teamId="base/england", name="England")
            player = dict(side=side, player="=123", human=2, character=3, characterName="A",
                          position=5, role="GK")
            row = dict(participant=player, stats=dict(possessionFrames=3, caught=dict(super=1)))
            match = dict(mode="minibattle", seriesId=series, status=status, rows=[row], teams=teams)
            (folder / "summary.json").write_text(json.dumps(match))
        output = self.root / "players.csv"
        export(self.root, "a", output)
        with output.open(encoding="utf-8-sig", newline="") as stream:
            row, = csv.DictReader(stream, delimiter=";")
        self.assertEqual(row["games"], "2")
        self.assertEqual(row["possessionMs"], "99")
        self.assertEqual(row["caught.super"], "2")
        self.assertEqual(row["player"], "'=123")


if __name__ == "__main__":
    unittest.main()
