"""Audit E46.q matched fixtures, actual shot types and saved pad streams."""
import argparse
import base64
from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor
from itertools import product
import json
from pathlib import Path
import re
import subprocess

from check_report import check_shots


def check_client(executable, pack, directory, clips, scores):
    """Run the actual presentation as well as Fixture's headless input check."""
    project = Path.cwd() / "godot"

    def play(item):
        i, clip = item
        log = directory / f"replay{i}.log"
        result = subprocess.run([executable, "--headless", "--path", project, "--log-file", log,
                                 "--fixed-fps", "60", "--quit-after", "60000", "--", "--pack", pack,
                                 "--coach-replay", directory / f"match-{i}.json", "--smoke-autoplay"],
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=300)
        output = result.stdout.decode("utf-8", errors="replace")
        final = re.search(r"KUNIO COACH final (\d+)-(\d+).*steps=(\d+)", output)
        expected = (*scores[clip["Seed"], clip["Side"], clip["Candidate"]], clip["Steps"])
        if result.returncode or not final or tuple(map(int, final.groups())) != expected:
            raise RuntimeError(f"Client replay {i}, expected {expected}. See {log}\n{output[-400:]}")
        return i

    with ThreadPoolExecutor(max_workers=4) as pool:
        for i in pool.map(play, enumerate(clips, 1)):
            print("Godot replay", i, "ok", flush=True)


def verify(directory, archive, godot=None, pack=None):
    def read(name):
        return json.loads((directory / name).read_bytes())

    run = read("run.json")
    assert not run["Incomplete"]
    old, new = run["Plans"]
    assert old["Options"] == 8159 and new == dict(old, Options=8159 | 8192 | 16384)
    high = run["high"]
    assert len(high) == 14
    expected = set()
    for key, base, batches, n in [("hard", 40000, 4, 60), ("control", 49000, 4, 60),
                                  ("fresh", 37100, 1, 120), ("rain", 32200, 1, 60),
                                  ("sand", 32400, 1, 60), ("mirror", 38000, 1, 84),
                                  ("twelve", 38200, 1, 60), ("prime", 38400, 1, 60)]:
        variants = [1] if key in ("prime", "twelve") else range(2)
        sides = [0] if key == "prime" else range(2)
        for v, s, batch, i in product(variants, sides, range(batches), range(n)):
            expected.add((key, base + batch*1000 + i, s, v))
    assert run["count"] == len(expected) == 3396
    fixtures, hashes, scores = {}, {}, {}
    samples, per_team = defaultdict(Counter), defaultdict(Counter)
    with (directory / "games.jsonl").open(encoding="utf-8") as lines:
        for record in map(json.loads, lines):
            row = record["Game"]
            key, v, s, m = row["Opponent"], row["Candidate"], row["Side"], row["Match"]
            seed, teams = m["Seed"], m["Teams"]
            expected.remove((key, seed, s, v))
            assert fixtures.setdefault(seed, teams) == teams
            assert m["Seconds"] == 120 and m["Weather"] == {"rain": "Rain", "sand": "Sand"}.get(key, "Dry")
            assert m["Coached"][s] and m["Coached"][1-s] == (key in ("twelve", "prime"))
            if key == "mirror":
                assert teams == [(seed-38000) % 14]*2
            else:
                lo, hi = sorted(run["Strengths"][j] for j in teams)
                assert lo*110 >= hi*100
            hashes[seed, s, v] = m["Hash"], m["Steps"]
            scores[seed, s, v] = tuple(team["Goals"] for team in m["Stats"])
            check_shots(m)
            a, b = m["Stats"][s]["Goals"], m["Stats"][1-s]["Goals"]
            t = samples[key, v]
            t.update(Wins=a>b, Draws=a==b, Losses=a<b, Scored=a, Conceded=b)
            for shot in m["Shots"][s]:
                super_id = shot["Super"]
                assert (shot["Kind"] == "super") == (super_id > 0)
                low = not (high[teams[s]] & (1 << shot["Character"]))
                t.update(shots=1, supers=super_id>0, close=super_id==1, long=super_id==2,
                         low=low, low_supers=low and super_id>0, goals=super_id>0 and shot["Outcome"]=="goal")
                if key == "mirror":
                    per_team[teams[s], v].update(shots=1, supers=super_id>0)
            for shot in m["Shots"][1-s]:
                if shot["Kind"] == "super":
                    t.update(catches=shot["Outcome"]=="catch", parries=shot["Reason"]=="deflect",
                             rebounds=shot["Reason"]=="rebound")
                t.update(follow=shot["Outcome"]=="goal" and shot["FollowUp"])
            for p in record["Pickups"]:
                assert p["Player"] in (2, 3) and 0 <= p["Step"] < m["Steps"]
            for o in record["Openings"]:
                if o["Side"] != s:
                    continue
                assert o["Receiver"] == -1 or o["Receiver"] % 2 == s
                t.update(fw=o["Receiver"]//2 == 1, centre=o["Receiver"]//2 == 2,
                         return_pass=o["Receiver"]//2 == 2 and o["Next"]=="Pass")
    assert not expected
    for row in run["totals"]:
        summary = row["Score"]
        t = samples[summary["Opponent"], row["Candidate"]]
        for k in ("Wins", "Draws", "Losses", "Scored", "Conceded"):
            assert summary[k] == t[k]
    dry = [sum((samples[k, v] for k in ("hard", "control", "fresh")), Counter()) for v in range(2)]
    for v in range(2):
        print(v + 12, dry[v])
    assert dry[1]["low_supers"] > dry[0]["low_supers"] and dry[1]["parries"] > dry[0]["parries"]
    assert all(dry[1][k] for k in ("close", "long", "fw", "return_pass"))
    assert all(per_team[i, 1]["supers"] for i in range(14))
    for k in ("hard", "control", "fresh"):
        t = samples[k, 1]
        assert 10*t["Wins"] >= 9*(t["Wins"] + t["Draws"] + t["Losses"])
    if archive:
        prior = set()
        with archive.open(encoding="utf-8") as lines:
            for record in map(json.loads, lines):
                g = record["Game"]
                if g["Opponent"] not in ("hard", "control", "rain", "sand") or g["Candidate"] != 1:
                    continue
                m = g["Match"]
                k = m["Seed"], g["Side"], 0
                assert hashes[k] == (m["Hash"], m["Steps"])
                prior.add(k)
        assert len(prior) == 1200
        print("1200 Prime 12 controls reproduced")
    clips = run["replays"]
    assert any(c["Second"] is not None and c["Second"] != c["Seek"] for c in clips)
    for i, clip in enumerate(clips, 1):
        tape = read(f"match-{i}.json")
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert all(not b & 48 and b & 3 != 3 and b & 12 != 12 for b in pads)
        assert hashes[clip["Seed"], clip["Side"], clip["Candidate"]] == (tape["FinalHash"], len(pads)//12)
        assert tape["FinalHash"] == clip["Hash"] and tape["Seed"] == clip["Seed"]
        assert len(pads) == 12 * clip["Steps"] and 0 <= clip["Seek"] < clip["Steps"]
    print(len(hashes), "games,", len(clips), "replays")
    if godot:
        check_client(godot.resolve(), pack.resolve(), directory.resolve(), clips, scores)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path)
    parser.add_argument("--godot", type=Path, help="Godot .NET console executable for full client playback")
    parser.add_argument("--pack", type=Path, default=Path("artifacts/packs/classic"))
    args = parser.parse_args()
    verify(args.directory, args.archive, args.godot, args.pack)
