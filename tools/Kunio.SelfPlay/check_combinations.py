"""Reconstruct the E46.i schedules, scoring, catch comparisons and checkpoint inputs."""
import argparse
import base64
from collections import Counter, defaultdict
from itertools import combinations, product
import json
from pathlib import Path
import re

from check_report import check_shots


def schedules(ratings):
    ids = sorted(range(14), key=ratings.__getitem__)
    practice, reserved = [], []
    for a, b in combinations(ids, 2):
        if 110 * ratings[a] >= 100 * ratings[b]:
            (practice if ids.index(b) == ids.index(a)+1 else reserved).append([a, b])
    for key, option, n, s in product(("hard", "seven"), range(4), range(60), range(2)):
        yield ("selection", key, option, 18000+n, s), practice[n % len(practice)]
    for key, base in (("hard", 22000), ("control", 27000)):
        for option, batch, n, s in product(range(3), range(4), range(60), range(2)):
            yield ("games", key, option, base+1000*batch+n, s), reserved[n % len(reserved)]
    for option, n, s in product(range(3), range(120), range(2)):
        yield ("games", "seven", option, 19000+n, s), reserved[n % len(reserved)]
    for n, s in product(range(60), range(2)):
        yield ("games", "practice", 1, 20000+n, s), practice[n % len(practice)]


def verify(directory, archive):
    def read(name):
        return json.loads((directory / name).read_text(encoding="utf-8"))

    run = read("run.json")
    assert not run["Incomplete"] and run["window"] == 600
    old, chosen, plain = run["policies"]
    assert chosen["Options"] == 31 and old == dict(chosen, Options=15) and plain == dict(chosen, Options=23)
    schedule = dict(schedules(run["Strengths"]))
    assert len(schedule) == run["count"] == 4680
    scores, games, controls, probes = defaultdict(list), {}, {}, {}
    actions, links = Counter(), Counter()
    for phase in ("selection", "games"):
        with (directory / (phase + ".jsonl")).open(encoding="utf-8") as lines:
            for data in map(json.loads, lines):
                row = data if phase == "selection" else data["Game"]
                m, side = row["Match"], row["Side"]
                key, variant, seed = row["Opponent"], row["Candidate"], m["Seed"]
                assert schedule.pop((phase, key, variant, seed, side)) == m["Teams"]
                check_shots(m)
                assert m["Seconds"] == 120 and m["Weather"] == "Dry" and not (m["RainSteps"] or m["WindSteps"])
                assert m["Coached"][side] and m["Coached"][1-side] == (key in ("practice", "seven"))
                score = [t["Goals"] for t in m["Stats"]]
                scores[phase, key, variant].append((score[side], score[1-side]))
                if phase == "selection":
                    continue
                games[seed, side, variant] = m["Hash"], m["Steps"], score
                if variant == 0 and key == "hard":
                    controls[seed, side] = m["Hash"]
                if variant == 2:
                    assert data["Teams"][side]["TestsReleased"] == 0
                if variant != 1 or key == "practice":
                    continue
                t = data["Teams"][side]
                actions.update({k: v for k, v in t.items() if isinstance(v, int)})
                for link in data["Links"]:
                    if link["Player"] % 2 == side:
                        assert any(a["Step"] == link["Step"] and a["Player"] == link["Player"] and a["Z"] > 0
                                   for a in m["Shots"][side])
                        links[link["Name"]] += 1
                costs = [c for c in data["Costs"] if c["Side"] == side]
                assert sum(c["Targeted"] for c in costs) == t["TestsCost"]
                for i, c in enumerate(costs):
                    assert 0 <= c["After"] < c["Before"]
                    assert any(a["Outcome"] == "catch" and a["Other"] == 11-side and a["Player"] == c["Shooter"]
                               and a["Kind"] == c["Kind"] and a["EndStep"] == c["Step"] for a in m["Shots"][side])
                    if i and not c["Targeted"]:
                        continue
                    goal = next((e for e in data["Goals"] if e["Half"] == c["Half"] and
                                 c["Step"] < e["Step"] <= c["Step"]+run["window"]), None)
                    probes[seed, side, c["Step"]] = key, c, i == 0, goal
    assert not schedule
    print(links, actions)

    def verify_score(phase, variant, summary):
        pairs = scores.pop((phase, summary["Opponent"], variant))
        wins = sum(a > b for a, b in pairs)
        losses = sum(a < b for a, b in pairs)
        total, against = map(sum, zip(*pairs))
        assert [wins, len(pairs)-wins-losses, losses, total, against] == [
            summary[k] for k in ("Wins", "Draws", "Losses", "Scored", "Conceded")]
        return 3*(wins-losses)+total-against

    for i, entry in enumerate(run["scores"]):
        assert entry["Points"] == sum(verify_score("selection", i, entry[k]) for k in ("Hard", "Seven"))
    best = max((s for s in run["scores"] if s["Hard"]["Wins"] >= 108), key=lambda s: s["Points"])
    assert best == run["best"] and best["Options"] == chosen["Options"]
    for row in run["totals"]:
        for series in row["Series"]:
            verify_score("games", row["Candidate"], series)
            if row["Candidate"] == 1 and series["Opponent"] in ("hard", "control"):
                assert series["Wins"] >= 432
    assert not scores
    for p in read("study.json"):
        seed, side, c = p["Seed"], p["Side"], p["Contact"]
        assert probes.pop((seed, side, c["Step"])) == (p["Opponent"], c, p["First"], p["Actual"])
        for flag, branch in (("Scored", "Actual"), ("WithoutCost", "Restored")):
            goal = p[branch]
            if goal is not None:
                assert goal["Half"] == c["Half"] and c["Step"] < goal["Step"] <= c["Step"]+run["window"]
            assert p[flag] == (goal is not None and goal["Side"] == side)
    assert not probes
    if archive:
        with archive.open(encoding="utf-8") as lines:
            reference = {(g["Match"]["Seed"], g["Side"]): g["Match"]["Hash"]
                         for r in map(json.loads, lines) for g in [r["Game"]]
                         if g["Opponent"] == "control" and g["Candidate"] == 1}
        assert len(reference) == 480 and controls == reference
        print("480 archived version 7 hashes matched")

    demos = []
    clips = run["replays"]
    assert len({c["Hash"] for c in clips}) == len(clips)
    assert [c["Seed"] for c in clips[:4]] == [27002, 27002, 19003, 19003]
    for i, clip in enumerate(clips, 1):
        tape = read(f"match-{i}.json")
        page = (directory / f"match-{i}.html").read_text(encoding="utf-8")
        data = json.loads(page.split('id="data">', 1)[1].split('</script>', 1)[0])
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert all(not b & 48 and b & 3 != 3 and b & 12 != 12 for b in pads)
        assert tape["FinalHash"] == clip["Hash"] and data["title"] == clip["Title"]
        assert tape["Seed"] == clip["Seed"] and len(pads) == 12 * clip["Steps"]
        assert games[clip["Seed"], clip["Side"], clip["Candidate"]] == (
            clip["Hash"], clip["Steps"], data["frames"][-1][2:4])
        assert 0 <= clip["Seek"] < len(data["frames"])
        if clip["Split"] is not None:
            demos.append((clip["Split"], pads, tape["Config"], clip["Seek"], data["frames"][:clip["Seek"]+1]))
    a, b = demos
    assert a[0] == b[0] and a[2:] == b[2:]
    assert next(i for i, (x, y) in enumerate(zip(a[1], b[1])) if x != y) // 12 == a[0]
    links = re.findall(r"href='match-(\d+).html#step=(\d+)'", (directory/"index.html").read_text(encoding="utf-8"))
    assert [(int(i), int(step)) for i, step in links] == [(i, c["Seek"]) for i, c in enumerate(clips, 1) if c["Seek"]]
    print(f"{run['count']} matches, {len(read('study.json'))} comparisons, {len(clips)} tapes, first divergence {a[0]}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path, help="Coach7-verified/games.jsonl")
    args = parser.parse_args()
    verify(args.directory, args.archive)
