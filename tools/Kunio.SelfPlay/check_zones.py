"""Verify the E46.n paired schedule, goals, spacing, observed corner and replay inputs."""
import argparse
import base64
from collections import Counter, defaultdict
from itertools import combinations, product
import json
from pathlib import Path

from check_report import check_shots


def verify(directory, archive):
    def read(name):
        return json.loads((directory / name).read_bytes())

    run = read("run.json")
    assert not run["Incomplete"] and run["count"] == 2448
    old, new, keeper = run["Plans"]
    assert old["Options"] == 223 and keeper == dict(old, Options=223 | 512)
    assert new == dict(keeper, Options=keeper["Options"] | 256 | 1024)
    ratings = run["Strengths"]
    ids = sorted(range(len(ratings)), key=ratings.__getitem__)
    pairs = [[a, b] for a, b in combinations(ids, 2)
             if ids.index(b) > ids.index(a)+1 and 100*ratings[b] <= 110*ratings[a]]
    expected = {}
    for key, base in (("hard", 40000), ("control", 49000)):
        for version, batch, n, s in product(range(2), range(4), range(60), range(2)):
            expected[key, version, base+1000*batch+n, s] = pairs[n % len(pairs)]
    for n, s in product(range(120), range(2)):
        expected["ten", 1, 53000+n, s] = pairs[n % len(pairs)]
    for v, n, s in product(range(3), range(24), range(2)):
        expected["corner", v, 46000+2*n, s] = expected["regular", v, 54000+n, s] = [12+s, 13-s]

    games, scores, corners = {}, defaultdict(Counter), defaultdict(Counter)
    counts = [Counter(), Counter()]
    with (directory / "games.jsonl").open(encoding="utf-8") as lines:
        for record in map(json.loads, lines):
            row = record["Game"]
            key, v, s, m = row["Opponent"], row["Candidate"], row["Side"], row["Match"]
            assert expected.pop((key, v, m["Seed"], s)) == m["Teams"]
            assert m["Seconds"] == 120 and m["Weather"] == "Dry"
            hard = key in ("hard", "control")
            assert m["Coached"][s] and m["Coached"][1-s] != hard
            check_shots(m)
            for side in range(2):
                roles = record["Distribution"][side::2]
                assert len(roles) == 6 and all(t["Completed"]+t["Cut"] <= t["Attempts"] for t in roles)
                assert sum(t["Attempts"] for t in roles) == m["Stats"][side]["Passes"]
                assert sum(t["Completed"] for t in roles) == m["Stats"][side]["Completed"]
            games[m["Seed"], s, v] = m["Hash"], m["Steps"]
            a, b = m["Stats"][s]["Goals"], m["Stats"][1-s]["Goals"]
            scores[key, v].update(Wins=a > b, Draws=a == b, Losses=a < b, Scored=a, Conceded=b)
            t = record["Teams"][s]
            assert 0 <= t["Three"] <= t["Close"] <= t["Open"]
            assert 0 <= t["AllBehind"] <= t["SameHalf"] <= t["Open"]
            assert 0 <= t["OpeningWide"] <= t["Opening"]
            if hard:
                counts[v].update(t)
                counts[v].update(Attempts=m["Stats"][s]["Passes"], Completed=m["Stats"][s]["Completed"])
                if v == 1 and m["Seed"] == 50008 and s == 0:
                    assert all(a["Outcome"] != "ownGoal" for a in m["Shots"][s])
            elif key in ("corner", "regular"):
                starts = [c["Step"] for c in record["Corners"] if c["Side"] != s]
                shots = [a for a in m["Shots"][1-s] if a["Kind"] == "super" and
                         any(0 <= a["Step"] - start < 220 for start in starts)]
                corners[key, v].update(corners=len(starts), supers=len(shots),
                                       goals=sum(a["Outcome"] == "goal" for a in shots))
                if m["Seed"] == 46000 and s == 0 and v != 1:
                    assert 3616 in starts
                    first = next(a for a in m["Shots"][1] if a["Step"] >= 3616)
                    assert first["Step"] == 3758 and first["Outcome"] == ("parry" if v == 0 else "catch")
    assert not expected and len(games) == run["count"]
    for row in run["totals"]:
        summary = row["Score"]
        result = scores.pop((summary["Opponent"], row["Candidate"]))
        assert all(summary[k] == value for k, value in result.items())
        if row["Candidate"] == 1 and summary["Opponent"] in ("hard", "control"):
            assert result["Wins"] >= 432
    assert not scores
    for name in ("Three", "SameHalf", "OpeningWide"):
        denom = "Opening" if name == "OpeningWide" else "Open"
        assert counts[1][name] * counts[0][denom] < counts[0][name] * counts[1][denom]
    assert counts[1]["CrowdActions"] and counts[1]["Elbows"] and counts[1]["Steered"] > counts[0]["Steered"]
    assert counts[1]["ReceivedCorners"] > counts[0]["ReceivedCorners"]
    assert counts[1]["Completed"] * counts[0]["Attempts"] > counts[0]["Completed"] * counts[1]["Attempts"]
    assert corners["corner", 0]["goals"] > corners["corner", 2]["goals"]
    if archive:
        with archive.open(encoding="utf-8") as lines:
            prior = [r["Game"] for r in map(json.loads, lines)
                     if r["Game"]["Opponent"] == "control" and r["Game"]["Candidate"] == 1]
        assert len(prior) == 480
        for row in prior:
            m = row["Match"]
            assert games[m["Seed"], row["Side"], 0] == (m["Hash"], m["Steps"])
        print("480 controls match the prior archive")

    assert len(run["replays"]) >= 7 and run["replays"][6]["Seek"] > 0
    for i, clip in enumerate(run["replays"], 1):
        tape = read(f"match-{i}.json")
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert all(not b & 48 and b & 3 != 3 and b & 12 != 12 for b in pads)
        assert tape["FinalHash"] == clip["Hash"] and tape["Seed"] == clip["Seed"]
        assert len(pads) == 12 * clip["Steps"]
        assert games[clip["Seed"], clip["Side"], clip["Candidate"]] == (clip["Hash"], clip["Steps"])
    print(len(games), "games,", len(run["replays"]), "replays")
    print("Korea at Hard speed", [dict(corners["corner", v]) for v in range(3)])


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path)
    args = parser.parse_args()
    verify(args.directory, args.archive)
