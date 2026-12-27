"""Audit E46.g schedules, outcomes and input tapes independently of the C# scorer."""
import argparse
import base64
import collections
import itertools
import json
from pathlib import Path

from check_report import check_shots


def verify(directory, archive):
    run = json.loads((directory / "run.json").read_text(encoding="utf-8"))
    assert not run["Incomplete"]
    assert run["Reference"] == [60000, 53000, 47000, 48000]
    assert run["Fresh"] == [5000, 6000, 7000, 8000]
    assert run["Target"] == 432
    strengths = run["Strengths"]
    teams = sorted(range(len(strengths)), key=strengths.__getitem__)
    adjacent, reserved = [], []
    for i, j in itertools.combinations(teams, 2):
        if 100 * strengths[j] <= 110 * strengths[i]:
            (adjacent if teams.index(j) == teams.index(i) + 1 else reserved).append([i, j])
    assert len(teams) == 14 and adjacent and reserved
    results = collections.defaultdict(list)
    matches = {}
    seen = set()
    hashes = {}
    for file in ("selection", "paired", "extra"):
        with (directory / (file + ".jsonl")).open(encoding="utf-8") as lines:
            for line in lines:
                row = json.loads(line)
                m, side = row["Match"], row["Side"]
                series = file if file == "selection" else row["Opponent"]
                assert file == {"selection": "selection", "hard": "paired", "fresh": "paired",
                                "mirrorHard": "extra", "previous": "extra"}[series]
                key = series, row["Candidate"], m["Seed"], side
                assert key not in seen
                seen.add(key)
                check_shots(m)
                assert m["Seconds"] == 120 and m["Weather"] == "Dry" and not (m["RainSteps"] or m["WindSteps"])
                assert m["Coached"][side] and m["Coached"][1-side] == (series == "previous")
                stats = m["Stats"]
                score = [s["Goals"] for s in stats]
                matches[m["Hash"]] = m["Seed"], m["Steps"], score
                results[key[:2]].append((score[side], score[1-side]))
                if series == "selection":
                    expected = adjacent[(m["Seed"] - 26000) % len(adjacent)]
                elif series == "mirrorHard":
                    expected = [(m["Seed"] - 9000) % len(teams)] * 2
                else:
                    expected = reserved[m["Seed"] % 1000 % len(reserved)]
                assert m["Teams"] == expected
                if series == "hard" and not row["Candidate"]:
                    hashes[m["Seed"], side, tuple(expected)] = m["Hash"]

    expected_keys = set()
    def schedule(name, variants, bases, count):
        for v, base, n, s in itertools.product(range(variants), bases, range(count), range(2)):
            expected_keys.add((name, v, base+n, s))
    schedule("selection", 5, [26000], 130)
    schedule("hard", 2, run["Reference"], 60)
    schedule("fresh", 2, run["Fresh"], 60)
    schedule("mirrorHard", 1, [9000], 140)
    schedule("previous", 1, [10000], 60)
    assert expected_keys == seen and len(seen) == run["count"] == 3620

    def summary(name, variant, recorded):
        pairs = results[name, variant]
        wins = sum(a > b for a, b in pairs)
        draws = sum(a == b for a, b in pairs)
        losses = len(pairs) - wins - draws
        scored, conceded = map(sum, zip(*pairs))
        assert [wins, draws, losses, scored, conceded] == [
            recorded[k] for k in ("Wins", "Draws", "Losses", "Scored", "Conceded")]
        return wins, -losses, scored-conceded

    assert len(run["candidates"]) == len(run["plans"]) == 5
    ranks = [summary("selection", i, t) for i, t in enumerate(run["candidates"])]
    assert run["winner"] == ranks.index(max(ranks))
    assert run["plans"][run["winner"]] == run["current"]
    assert [(p["RepeatRun"], p["Press"]) for p in run["plans"]] == [(False, 0)] + [(True, i) for i in range(4)]
    for name in ("hard", "fresh", "mirrorHard", "previous"):
        paired = name in ("hard", "fresh")
        totals = next(t for t in run["totals"] if t["Opponent"] == name)
        won = summary(name, int(paired), totals)[0]
        if paired:
            summary(name, 0, next(t for t in run["baseline"] if t["Opponent"] == name))
            assert won >= 432
        print(f'{name}: {won}/{len(results[name, int(paired)])} wins')
    assert run["passed"]
    if archive:
        previous = json.loads(archive.read_text(encoding="utf-8"))
        assert previous["GameplayHash"] == run["GameplayHash"]
        assert hashes == {(r["Seed"], r["Side"], tuple(r["Teams"])): r["Hash"]
                          for r in previous["rows"] if r["Version"] == "both"}
        print(f"{len(hashes)} archived Coach5 match hashes reproduced")
    clips = run["replays"]
    expected_starts = [base+i for i, base in enumerate(run["Fresh"]) for _ in range(2)]
    assert [c["Seed"] for c in clips[2:10]] == expected_starts
    assert len(clips) >= 14
    for i, clip in enumerate(clips, 1):
        tape = json.loads((directory / f"match-{i}.json").read_text(encoding="utf-8"))
        page = (directory / f"match-{i}.html").read_text(encoding="utf-8")
        data = json.loads(page.split('id="data">', 1)[1].split('</script>', 1)[0])
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert all(not b & 48 and b & 3 != 3 and b & 12 != 12 for b in pads)
        assert tape["FinalHash"] == clip["Hash"] and data["title"] == clip["Title"]
        assert tape["Seed"] == clip["Seed"] and len(pads) == 12 * clip["Steps"]
        assert matches[clip["Hash"]] == (clip["Seed"], clip["Steps"], data["frames"][-1][2:4])
    print(f"{len(clips)} checkpoint tapes matched. All {len(seen)} fixtures accounted for.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path, help="Coach5/variants.json")
    args = parser.parse_args()
    verify(args.directory, args.archive)
