"""Verify schedules, scores and the two fitted values on private training artifacts."""
from collections import Counter, defaultdict
from pathlib import Path
import base64
import json
import sys

from fit_support import fit, fit_space


def verify(path, practice):
    data = json.loads((path / "run.json").read_text())
    assert data["practice"] == practice and not data["Incomplete"]
    strengths = data["Strengths"]
    pairs, starts = set(), defaultdict(dict)
    records, hashes = defaultdict(Counter), set()
    for line in (path / "games.jsonl").open(encoding="utf-8-sig"):
        row = json.loads(line)
        g = row["Game"]
        game, side = g["Match"], g["Side"]
        candidate, rival = g["Candidate"], g["Opponent"]
        teams = tuple(game["Teams"])
        pairs.add(teams)
        x, y = sorted(strengths[t] for t in teams)
        assert 100 * y <= 110 * x and game["Seconds"] == 120
        assert game["Coached"][side] and game["Coached"][1 - side] == (rival == "old")
        assert game["Weather"] == {"rain": "Rain", "sand": "Sand"}.get(rival, "Dry")
        start = starts[rival, game["Seed"], teams]
        assert (side, candidate) not in start
        start[side, candidate] = game["Hash"]
        hashes.add((game["Seed"], game["Hash"], game["Steps"]))
        ours, theirs = [game["Stats"][i]["Goals"] for i in (side, 1 - side)]
        count = records[rival, candidate]
        count["Wins" if ours > theirs else "Losses" if ours < theirs else "Draws"] += 1
        count["Scored"] += ours
        count["Conceded"] += theirs
        assert all(s["Outcome"] != "pending" for group in game["Shots"] for s in group)
        for o in row["Openings"]:
            if o["Side"] == side and o["Choice"] == 0 and o["Finish"] == 1:
                assert 0 <= o["Pressure"] < 64
                count["switches"] += 1

    for (rival, _, _), start in starts.items():
        assert set(start) == {(s, c) for s in (0, 1) for c in range(len(data["plans"]))}
        if rival == "old":
            assert start[0, 0] == start[1, 0]
    assert len(starts) == (160 if practice else 480)
    for item in data["totals"]:
        score = item["Score"]
        actual = records[score["Opponent"], item["Candidate"]]
        for field in ("Wins", "Draws", "Losses", "Scored", "Conceded"):
            assert actual[field] == score[field]
    if not practice:
        assert records["hard", 1]["switches"] > 0
        tapes = list(path.glob("match-*.json"))
        assert tapes
        for tape in tapes:
            game = json.loads(tape.read_text())
            steps, rest = divmod(len(base64.b64decode(game["Pads"])), 12)
            assert not rest and (game["Seed"], game["FinalHash"], steps) in hashes
            assert tape.with_suffix(".html").exists()
        print(len(tapes), "verified tapes", records)
    return data["GameplayHash"], pairs


if __name__ == "__main__":
    reviews, practice, test = map(Path, sys.argv[1:])
    a, train_pairs = verify(practice, True)
    b, test_pairs = verify(test, False)
    assert a == b and not train_pairs.intersection(test_pairs)
    assert fit(reviews)["supportDepth"] == 542
    assert fit_space(practice / "games.jsonl", 1)["runUpSpace"] == 64
    print("OK", len(train_pairs), "practice and", len(test_pairs), "held-out pairings")
