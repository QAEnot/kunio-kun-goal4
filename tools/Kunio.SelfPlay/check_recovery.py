"""Verify E46.l paired controls, movement counts and replay inputs."""
import argparse
import base64
from collections import Counter, defaultdict
from itertools import combinations, product
import json
from pathlib import Path

from check_report import check_shots


def verify(directory, archive):
    def read(name):
        return json.loads((directory / name).read_text(encoding="utf-8"))

    run = read("run.json")
    assert run["count"] == 2160 and not run["Incomplete"]
    old, new = run["Plans"]
    assert old["Options"] == 31 and new == dict(old, Options=31 | 64 | 128)
    strength = run["Strengths"]
    ids = sorted(range(len(strength)), key=strength.__getitem__)
    pool = [[a, b] for a, b in combinations(ids, 2)
            if ids.index(b) > ids.index(a)+1 and 100*strength[b] <= 110*strength[a]]
    schedule = {}
    for key, base in (("hard", 34000), ("control", 40000)):
        for version, batch, n, side in product(range(2), range(4), range(60), range(2)):
            schedule[key, version, base+1000*batch+n, side] = pool[n % len(pool)]
    for n, side in product(range(120), range(2)):
        schedule["nine", 1, 44000+n, side] = pool[n % len(pool)]

    games, scores, counts = {}, defaultdict(Counter), [Counter(), Counter()]
    with (directory / "games.jsonl").open(encoding="utf-8") as lines:
        for record in map(json.loads, lines):
            row = record["Game"]
            key, v, s, m = row["Opponent"], row["Candidate"], row["Side"], row["Match"]
            assert schedule.pop((key, v, m["Seed"], s)) == m["Teams"]
            assert m["Seconds"] == 120 and m["Weather"] == "Dry" and not (m["RainSteps"] or m["WindSteps"])
            assert m["Coached"][s] and m["Coached"][1-s] == (key == "nine")
            check_shots(m)
            games[m["Seed"], s, v] = m["Hash"], m["Steps"]
            a, b = m["Stats"][s]["Goals"], m["Stats"][1-s]["Goals"]
            scores[key, v].update(Wins=a > b, Draws=a == b, Losses=a < b, Scored=a, Conceded=b)
            for t in record["Teams"]:
                assert 0 <= t["CarryExits"] <= t["Exits"] <= t["OutsideSteps"]
                assert t["CarryExits"] <= t["OutsideWithBall"] <= t["OutsideSteps"]
                assert t["Long"] <= t["Landings"] <= t["ProneSteps"]
                assert bool(t["Long"]) == (t["Longest"] > 12)
                assert t["PromptRises"] + t["Repeats"] <= t["Landings"]
            if key != "nine":
                t = record["Teams"][s]
                longest = max(t["Longest"], counts[v]["Longest"])
                counts[v].update(t)
                counts[v]["DivingOwnGoals"] += sum(
                    a["Outcome"] == "ownGoal" and a["Move"] == 0x31 for a in m["Shots"][s])
                counts[v]["Longest"] = longest
    assert not schedule and len(games) == run["count"]
    for row in run["totals"]:
        summary = row["Score"]
        result = scores.pop((summary["Opponent"], row["Candidate"]))
        assert all(summary[k] == value for k, value in result.items())
        if summary["Opponent"] != "nine" and row["Candidate"] == 1:
            assert result["Wins"] >= 432
    assert not scores
    for v, t in enumerate(counts):
        print(f"Prime {9+v} vs Hard", dict(t))
    assert counts[1]["OutsideWithBall"] < counts[0]["OutsideWithBall"]
    assert counts[1]["Long"] * counts[0]["Landings"] < counts[0]["Long"] * counts[1]["Landings"]
    # E46.m uses the same fixed Hard schedule as the nine own-goal regression.
    assert counts[1]["DivingOwnGoals"] == 0
    if archive:
        with archive.open(encoding="utf-8") as lines:
            prior = [r["Game"] for r in map(json.loads, lines)
                     if r["Game"]["Opponent"] == "control" and r["Game"]["Candidate"] == 1]
        assert len(prior) == 480
        for row in prior:
            m = row["Match"]
            assert games[m["Seed"], row["Side"], 0] == (m["Hash"], m["Steps"])
        print("480 controls match the prior archive")

    exercises = {e["Seed"]: e["Drill"] for e in run["exercises"]}
    assert set(exercises) == set(range(45000, 45036))
    for i, clip in enumerate(run["replays"], 1):
        tape = read(f"match-{i}.json")
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert all(not b & 48 and b & 3 != 3 and b & 12 != 12 for b in pads)
        assert tape["FinalHash"] == clip["Hash"] and tape["Seed"] == clip["Seed"]
        assert len(pads) == 12 * clip["Steps"]
        if clip["Candidate"] == -1:
            e = exercises[clip["Seed"]]
            assert e["Released"] and e["Jumped"] and e["Side"] == clip["Side"]
        else:
            assert games[clip["Seed"], clip["Side"], clip["Candidate"]] == (clip["Hash"], clip["Steps"])
    print(len(games), "games,", len(run["replays"]), "replays,", len(exercises), "separate exercises")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path)
    args = parser.parse_args()
    verify(args.directory, args.archive)
