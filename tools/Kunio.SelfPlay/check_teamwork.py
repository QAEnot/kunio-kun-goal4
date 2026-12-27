"""Verify E46.j paired schedules, centre shots, rebounds, outcomes and input tapes."""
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
    for key, option, n, s in product(("hard", "eight"), range(6), range(50), range(2)):
        yield ("selection", key, option, 32000+n, s), practice[n % len(practice)]
    for key, base in (("hard", 27000), ("control", 34000)):
        for option, batch, n, s in product(range(2), range(4), range(60), range(2)):
            yield ("games", key, option, base+1000*batch+n, s), reserved[n % len(reserved)]
    for n, s in product(range(120), range(2)):
        yield ("games", "eight", 1, 21000+n, s), reserved[n % len(reserved)]
    for n, s in product(range(60), range(2)):
        yield ("games", "practice", 1, 38000+n, s), practice[n % len(practice)]


def attacks(shots, plays, side):
    centres = [a for a in shots if a["Player"] in (side, 4+side)]
    assert len(centres) == len(plays)
    events = Counter()
    for a, p in zip(centres, plays):
        assert (a["Step"], a["Player"]) == (p["Step"], p["Shooter"])
        assert p["Marker"] == 2+side and p["Runner"] == p["Shooter"] ^ 4
        assert p["Close"] == (p["KeeperGap"] < 44 and p["Lateral"] < 14)
        for k in ("DivePad", "Dive", "Drill"):
            assert p[k] == -1 or a["Step"] <= p[k] <= a["EndStep"]
        assert p["Timed"] == (p["DivePad"] >= a["Step"] and 0 <= p["Dive"]-p["DivePad"] <= 6)
        for k in ("JumpPad", "StrikePad", "Return"):
            if p[k] >= 0:
                assert a["Outcome"] == "parry" and 0 < p[k]-a["EndStep"] <= 40
        finish = None
        if p["Return"] >= 0:
            finish = next(s for s in shots if s["Step"] == p["Return"])
            assert a["NextPlayer"] == finish["Player"] == p["Runner"]
            assert a["NextStep"] <= finish["Step"] and finish["Half"] == a["Half"] and finish["FollowUp"]
            assert not any(a["EndStep"] < s["Step"] < p["Return"] for s in shots)
        assert p["Aerial"] == (finish is not None and finish["Z"] > 0)
        assert p["Trio"] == (p["Run"] and p["Aerial"] and (p["Close"] or max(p["Dive"], p["Drill"]) >= 0))
        goal = p["Aerial"] and finish["Outcome"] == "goal"
        events.update(shots=1, parries=a["Outcome"] == "parry", dives=p["Dive"] >= 0, timed=p["Timed"],
                      jumps=p["JumpPad"] >= 0, air=p["Aerial"], goals=goal, trios=p["Trio"],
                      trio_goals=p["Trio"] and goal, timed_goals=p["Timed"] and goal)
    return events


def verify(directory, archive):
    def read(name):
        return json.loads((directory / name).read_text(encoding="utf-8"))

    run = read("run.json")
    old, chosen = run["policies"]
    assert not run["Incomplete"] and old["Options"] == 31
    assert old == dict(chosen, RunFrom=0, DiveLead=0, ReturnLead=0)
    schedule = dict(schedules(run["Strengths"]))
    assert len(schedule) == run["count"] == 3480
    scores, games, controls = defaultdict(list), {}, {}
    hard = [Counter(), Counter()]
    for phase in ("selection", "games"):
        with (directory / (phase + ".jsonl")).open(encoding="utf-8") as lines:
            for data in map(json.loads, lines):
                row = data["Game"]
                m, side = row["Match"], row["Side"]
                key, variant, seed = row["Opponent"], row["Candidate"], m["Seed"]
                assert schedule.pop((phase, key, variant, seed, side)) == m["Teams"]
                check_shots(m)
                assert m["Seconds"] == 120 and m["Weather"] == "Dry" and not (m["RainSteps"] or m["WindSteps"])
                assert m["Coached"][side] and m["Coached"][1-side] == (key in ("practice", "eight"))
                score = [t["Goals"] for t in m["Stats"]]
                scores[phase, key, variant].append((score[side], score[1-side]))
                events = [attacks(m["Shots"][s], data["Attacks"][s], s) for s in range(2)]
                if phase == "selection":
                    continue
                games[seed, side, variant] = m["Hash"], m["Steps"], score
                if variant == 0 and key == "hard":
                    controls[seed, side] = m["Hash"]
                if key in ("hard", "control"):
                    hard[variant].update(events[side])
    assert not schedule

    def verify_score(phase, variant, summary):
        pairs = scores.pop((phase, summary["Opponent"], variant))
        wins = sum(a > b for a, b in pairs)
        losses = sum(a < b for a, b in pairs)
        total, against = map(sum, zip(*pairs))
        assert [wins, len(pairs)-wins-losses, losses, total, against] == [
            summary[k] for k in ("Wins", "Draws", "Losses", "Scored", "Conceded")]
        return 3*(wins-losses)+total-against

    for entry in run["scores"]:
        assert entry["Points"] == sum(verify_score("selection", entry["Candidate"], entry[k]) for k in ("Hard", "Eight"))
    best = max((s for s in run["scores"] if s["Hard"]["Wins"] >= 90), key=lambda s: s["Points"])
    assert best == run["best"] and run["plans"][best["Candidate"]] == chosen
    for row in run["totals"]:
        for series in row["Series"]:
            verify_score("games", row["Candidate"], series)
            if row["Candidate"] == 1 and series["Opponent"] in ("hard", "control"):
                assert series["Wins"] >= 432
    assert not scores
    print("Hard", hard)
    if archive:
        with archive.open(encoding="utf-8") as lines:
            reference = {(g["Match"]["Seed"], g["Side"]): g["Match"]["Hash"]
                         for r in map(json.loads, lines) for g in [r["Game"]]
                         if g["Opponent"] == "control" and g["Candidate"] == 1}
        assert len(reference) == 480 and controls == reference
        print("480 archived version 8 hashes matched")

    clips = run["replays"]
    assert len({c["Hash"] for c in clips}) == len(clips)
    assert [c["Seed"] for c in clips[:4]] == [34002, 34002, 21003, 21003]
    paired = []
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
        if any(c["Seed"] == clip["Seed"] and c["Candidate"] != clip["Candidate"] for c in clips):
            paired.append((clip["Seek"], tape["Config"], data["frames"][:clip["Seek"]+1], pads))
    a, b = paired
    assert a[:3] == b[:3] and a[3] != b[3]
    links = re.findall(r"href='match-(\d+).html#step=(\d+)'", (directory/"index.html").read_text(encoding="utf-8"))
    assert [(int(i), int(step)) for i, step in links] == [(i, c["Seek"]) for i, c in enumerate(clips, 1) if c["Seek"]]
    print(f"{run['count']} matches, {len(clips)} tapes, {len(links)} seek links")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path, help="Coach8-verified/games.jsonl")
    args = parser.parse_args()
    verify(args.directory, args.archive)
