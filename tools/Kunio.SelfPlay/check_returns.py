"""Audit the paired return trials and optionally play the selected tapes in Godot."""
import argparse
import base64
from collections import Counter, defaultdict
import json
from pathlib import Path

from check_variety import check_client


def check(directory):
    run = json.loads((directory / "run.json").read_bytes())
    assert not run["Incomplete"]
    starts = defaultdict(set)
    scores = defaultdict(Counter)
    matches = {}
    for line in (directory / "games.jsonl").read_text(encoding="utf-8-sig").splitlines():
        g = json.loads(line)
        rival, seed, side, policy = (g[k] for k in ("Opponent", "Seed", "Side", "Candidate"))
        key = (rival, seed, tuple(g["Teams"]))
        assert (side, policy) not in starts[key]
        starts[key].add((side, policy))
        goals = g["Scored"], g["Conceded"]
        matches[seed, g["FinalHash"]] = (goals[::1-2*side], side, policy)
        if g.get("Control"):
            teams = g["Control"]
            assert [team["Goals"] for team in teams] == list(goals[::1-2*side])
            assert all(a["Side"] == side for a in g["Attempts"])
            for team in teams:
                assert 0 <= team["High"] <= team["Holds"]
                assert team["Kept"] + team["Lost"] + team["Escaped"] <= team["Pressed"]
                for stats in (team.get("Attacks", team), team.get("Trailing", {})):
                    if "Visits" not in stats:
                        continue
                    assert 0 <= stats["Finished"] <= min(stats["Visits"], team["Goals"])
                    for entries, converted in (("Tight","Converted"), ("Later","Recovered"), ("Switched","ScoreAfterSwitch")):
                        assert 0 <= stats[converted] <= min(stats[entries], stats["Finished"])
                        assert stats[entries] <= stats["Visits"]
                    if "LaterTight" in stats:
                        assert 0 <= stats["LaterTight"] <= min(stats["Tight"], stats["Later"])
                        assert 0 <= stats["LaterConverted"] <= min(stats["Converted"], stats["Recovered"], stats["LaterTight"])
                if "Trailing" in team:
                    assert all(value <= team["Attacks"][k] for k, value in team["Trailing"].items())
            assert sum(a["Outcome"] == "goal" for a in g["Attempts"]) <= goals[0]
        counts = scores[policy, rival]
        counts[("Losses", "Draws", "Wins")[1 + (goals[0] > goals[1]) - (goals[0] < goals[1])]] += 1
        counts.update(Scored=goals[0], Conceded=goals[1])
        for a in g["Against"]:
            assert a["Side"] != side
            own = a["Outcome"] == "parry" and 0 <= a["NextPlayer"] < 10 and a["NextPlayer"] % 2 == side
            if own:
                assert 0 < a["NextStep"] - a["EndStep"] <= 40
            assert not a["OutletPass"] or own
            assert not a["OutletReceived"] or a["OutletPass"]
            counts.update(Parry=a["Outcome"] == "parry", Catch=a["Outcome"] == "catch",
                          Deflect=a["Reason"] == "deflect", Own=own, Back=own and a["NextPlayer"] >= 8,
                          Pass=a["OutletPass"], Received=a["OutletReceived"],
                          Follow=a["FollowUp"], Goals=a["FollowUp"] and a["Outcome"] == "goal")
    expected = {(side, i) for side in range(2) for i in range(len(run["plans"]))}
    assert all(v == expected for v in starts.values())
    for item in run["totals"]:
        s = item["Score"]
        actual = scores[item["Key"], s["Opponent"]]
        for k, v in actual.items():
            assert v == {**s, **item["metrics"]}[k], (k, v, s)
    print(directory.name, len(starts) * len(expected), "games verified")
    return {teams for _, _, teams in starts}, matches


def main(args):
    practice, _ = check(args.training)
    control, matches = check(args.review)
    assert practice.isdisjoint(control)
    clips, scores = [], {}
    # check_client opens match-1, match-2, ... in numerical order.
    tapes = sorted(args.review.glob("match-*.json"), key=lambda p: int(p.stem.split("-")[-1]))
    for i, path in enumerate(tapes, 1):
        assert path.name == f"match-{i}.json"
        tape = json.loads(path.read_bytes())
        seed = tape["Seed"]
        score, side, candidate = matches[seed, int(tape["FinalHash"], 16)]
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert candidate == 1 and len(pads) % 12 == 0
        assert all(not (p & 48) and (p & 3) != 3 and (p & 12) != 12 for p in pads)
        scores[seed, side, candidate] = score
        clips.append(dict(Seed=seed, Side=side, Candidate=candidate, Steps=len(pads)//12))
    assert clips
    print(len(clips), "tapes verified")
    if args.godot:
        check_client(args.godot.resolve(), args.pack.resolve(), args.review.resolve(), clips, scores)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("training", type=Path)
    parser.add_argument("review", type=Path)
    parser.add_argument("--godot", type=Path)
    parser.add_argument("--pack", type=Path)
    main(parser.parse_args())
