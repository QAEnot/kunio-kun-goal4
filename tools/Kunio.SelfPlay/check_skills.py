"""Recount E46.h results and check the two-sided schedule, skill examples and tapes."""
import argparse
import base64
import collections
import itertools
import json
from pathlib import Path
import re

from check_report import check_shots


def schedule(strengths):
    teams = sorted(range(len(strengths)), key=strengths.__getitem__)
    adjacent, reserved = [], []
    for i, j in itertools.combinations(teams, 2):
        if strengths[j] * 100 <= strengths[i] * 110:
            (adjacent if teams.index(j) == teams.index(i) + 1 else reserved).append([i, j])
    assert len(teams) == 14 and adjacent and reserved
    for series, base in (("hard", 5000), ("fresh", 11000), ("control", 22000)):
        for version, batch, n, side in itertools.product(range(2), range(4), range(60), range(2)):
            yield (series, version, base + 1000 * batch + n, side), reserved[n % len(reserved)]
    for n, side in itertools.product(range(140), range(2)):
        yield ("mirrorHard", 0, 9000+n, side), [n % len(teams)] * 2
    for n, side in itertools.product(range(60), range(2)):
        yield ("previous", 0, 15000+n, side), reserved[n % len(reserved)]
        yield ("practice", 0, 16000+n, side), adjacent[n % len(adjacent)]


def verify(directory, archive):
    run = json.loads((directory / "run.json").read_text(encoding="utf-8"))
    assert not run["Incomplete"]
    assert run["old"]["Options"] == 0 and run["current"] == dict(run["old"], Options=15)
    pending = dict(schedule(run["Strengths"]))
    assert len(pending) == run["count"] == 3400
    scores = collections.defaultdict(list)
    games, hashes = {}, {}
    actions, counts = collections.Counter(), collections.Counter()
    with (directory / "games.jsonl").open(encoding="utf-8") as lines:
        for record in map(json.loads, lines):
            row = record["Game"]
            m, side = row["Match"], row["Side"]
            series, candidate = row["Opponent"], row["Candidate"]
            assert pending.pop((series, candidate, m["Seed"], side)) == m["Teams"]
            assert m["Seconds"] == 120 and m["Weather"] == "Dry" and not (m["RainSteps"] or m["WindSteps"])
            assert m["Coached"][side] and m["Coached"][1-side] == (series in ("previous", "practice"))
            check_shots(m)
            assert len(record["Teams"]) == 2
            score = [s["Goals"] for s in m["Stats"]]
            old = series in ("hard", "fresh", "control") and not candidate
            scores[old, series].append((score[side], score[1-side]))
            if old:
                if series == "hard":
                    hashes[m["Seed"], side, tuple(m["Teams"])] = m["Hash"]
                continue
            games[m["Seed"], side] = m["Hash"], m["Steps"], score
            t = record["Teams"][side]
            assert t["TestsCostNormal"] + t["TestsCostSuper"] <= t["TestsCost"]
            assert t["TestsCost"] <= t["TestsCaught"] <= t["TestsReleased"]
            assert t["TestsCaught"] + t["TestsScored"] <= t["TestsReleased"] <= m["Stats"][side]["Shots"]
            assert t["SpentLoss"] <= t["SpentCatches"]
            assert t["CoverBlocks"] <= t["CoveredShots"] <= m["Stats"][1-side]["Shots"]
            actions.update(t["Starts"])
            counts.update({k: v for k, v in t.items() if isinstance(v, int)})
    assert not pending and len(games) == 1960
    for old, key in ((True, "baseline"), (False, "totals")):
        for total in run[key]:
            pairs = scores.pop((old, total["Opponent"]))
            wins = sum(a > b for a, b in pairs)
            draws = sum(a == b for a, b in pairs)
            assert [wins, draws, len(pairs) - wins - draws, *map(sum, zip(*pairs))] == [
                total[k] for k in ("Wins", "Draws", "Losses", "Scored", "Conceded")]
            print(f'{key} {total["Opponent"]}: {wins}/{len(pairs)} wins')
            if not old and total["Opponent"] in ("hard", "fresh", "control"):
                assert wins >= 432
    assert not scores
    assert len(actions) == 7 and min(actions.values()) > 0
    assert counts["CoverBlocks"] and counts["CoverOnSuper"] == 0
    assert counts["TestsCost"] and counts["SpentCatches"] > counts["SpentLoss"]
    print(actions, counts)
    if archive:
        with archive.open(encoding="utf-8") as lines:
            previous = {(m["Seed"], row["Side"], tuple(m["Teams"])): m["Hash"]
                        for row in map(json.loads, lines) if row["Opponent"] == "fresh" and row["Candidate"] == 1
                        for m in [row["Match"]]}
        assert hashes == previous and len(hashes) == 480
        print("480 Coach6 hashes matched")

    clips = run["replays"]
    assert [c["Seed"] for c in clips[:4]] == [22002, 22002, 15003, 15003]
    examples = set()
    for i, clip in enumerate(clips, 1):
        tape = json.loads((directory / f"match-{i}.json").read_text(encoding="utf-8"))
        page = (directory / f"match-{i}.html").read_text(encoding="utf-8")
        data = json.loads(page.split('id="data">', 1)[1].split('</script>', 1)[0])
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert all(not b & 48 and b & 3 != 3 and b & 12 != 12 for b in pads)
        assert tape["FinalHash"] == clip["Hash"] and data["title"] == clip["Title"]
        assert tape["Seed"] == clip["Seed"] and len(pads) == 12 * clip["Steps"]
        assert games[clip["Seed"], clip["Side"]] == (clip["Hash"], clip["Steps"], data["frames"][-1][2:4])
        for h in data["highlights"]:
            if (h["player"] % 2 == clip["Side"]) != (h["move"] == "Ловля с потерей сил"):
                examples.add((str(i), str(max(0, h["index"] - 28)), h["move"]))
    page = (directory / "index.html").read_text(encoding="utf-8")
    links = re.findall(r"href='match-(\d+).html#step=(\d+)'>([^<]+) ↗", page)
    assert set(links) <= examples and len(links) == 11
    assert {label for _, _, label in links} == actions.keys() | {
        "Страховка ворот", "Ловля без потери сил", "Проверка вратаря", "Ловля с потерей сил"}
    print(f"{len(clips)} checkpoint tapes, {len(links)} skill links and {run['count']} matches verified")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path, help="Coach6/paired.jsonl")
    args = parser.parse_args()
    verify(args.directory, args.archive)
