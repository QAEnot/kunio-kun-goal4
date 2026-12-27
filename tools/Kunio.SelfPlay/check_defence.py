"""Check E46.p controls, event links, archived Prime 11 hashes and paired replay inputs."""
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
    assert run["count"] == 4080 and not run["Incomplete"]
    old, new, keeper = run["Plans"]
    assert old["Options"] == 2015 and keeper == dict(old, Options=2015 | 4096)
    assert new == dict(keeper, Options=keeper["Options"] | 2048)
    ratings = run["Strengths"]
    ids = sorted(range(len(ratings)), key=ratings.__getitem__)
    pairs = [[a, b] for a, b in combinations(ids, 2)
             if ids.index(b) > ids.index(a)+1 and 100*ratings[b] <= 110*ratings[a]]
    expected = {}
    for key, base in (("hard", 40000), ("control", 49000), ("fresh", 61000), ("rain", 32200),
                      ("sand", 32400), ("eleven", 32600)):
        variants = [1] if key == "eleven" else range(3 if key == "hard" else 2)
        batches = 4 if key in ("hard", "control", "fresh") else 1
        for v, batch, n, s in product(variants, range(batches), range(120 if key == "eleven" else 60), range(2)):
            expected[key, v, base+1000*batch+n, s] = pairs[n % len(pairs)]

    scores, hashes, series = defaultdict(Counter), {}, defaultdict(Counter)
    checkpoints = {(c["Seed"], c["Side"], c["Candidate"]): None for c in run["replays"]}
    with (directory / "games.jsonl").open(encoding="utf-8") as lines:
        for record in map(json.loads, lines):
            row = record["Game"]
            key, v, s, m = row["Opponent"], row["Candidate"], row["Side"], row["Match"]
            assert expected.pop((key, v, m["Seed"], s)) == m["Teams"]
            assert m["Seconds"] == 120 and m["Weather"] == {"rain": "Rain", "sand": "Sand"}.get(key, "Dry")
            assert m["Coached"][s] and m["Coached"][1-s] == (key == "eleven")
            hashes[m["Seed"], s, v] = (m["Hash"], m["Steps"])
            if (m["Seed"], s, v) in checkpoints:
                checkpoints[m["Seed"], s, v] = record
            check_shots(m)
            a, b = m["Stats"][s]["Goals"], m["Stats"][1-s]["Goals"]
            scores[key, v].update(Wins=a > b, Draws=a == b, Losses=a < b, Scored=a, Conceded=b)
            t = series[key, v]
            supers = [shot for shot in m["Shots"][1-s] if shot["Kind"] == "super"]
            t.update(supers=len(supers), direct=sum(shot["Outcome"] == "goal" for shot in supers))
            times = set()
            attempts, cuts = Counter(), Counter()
            for e in record["Exits"]:
                p, step, receiver = e["Player"], e["Step"], e["Receiver"]
                assert 6 <= p < 12 and 0 <= step < m["Steps"]
                attempts[p] += 1
                cut = receiver >= 0 and p % 2 != receiver % 2
                if receiver >= 0:
                    assert receiver < 12 and step <= e["Contact"] < m["Steps"]
                else:
                    assert e["Contact"] == -1
                if cut:
                    cuts[p] += 1
                if e["Goal"] >= 0:
                    assert cut and 0 <= e["Goal"]-e["Contact"] <= 75 and e["Goal"] not in times
                    times.add(e["Goal"])
                if p % 2 == s:
                    t.update(exits=1, cut=cut, lost=e["Goal"] >= 0)
            for p in attempts:
                assert attempts[p] <= record["Distribution"][p]["Attempts"]
                assert cuts[p] <= record["Distribution"][p]["Cut"]
            assert len(times) <= a+b
    assert not expected and len(hashes) == run["count"]
    for row in run["totals"]:
        summary = row["Score"]
        key, v = summary["Opponent"], row["Candidate"]
        score = scores.pop((key, v))
        assert all(summary[k] == value for k, value in score.items())
        if v == 1 and key in ("hard", "control", "fresh"):
            assert score["Wins"] >= 432
        print(key, v+11 if v != 2 else "keeper", score["Wins"], score["Conceded"], dict(series[key, v]))
    assert not scores
    if archive:
        prior = set()
        with archive.open(encoding="utf-8") as lines:
            for record in map(json.loads, lines):
                g = record["Game"]
                if g["Opponent"] not in ("hard", "control") or g["Candidate"] != 1:
                    continue
                m = g["Match"]
                k = m["Seed"], g["Side"], 0
                assert hashes[k] == (m["Hash"], m["Steps"])
                prior.add(k)
        assert len(prior) == 960
        print("960 Prime 11 controls reproduced")

    tapes, pairs_checked = {}, Counter()
    for i, clip in enumerate(run["replays"], 1):
        tape = read(f"match-{i}.json")
        pads = base64.b64decode(tape["Pads"], validate=True)
        assert all(not b & 48 and b & 3 != 3 and b & 12 != 12 for b in pads)
        seed, side, variant = clip["Seed"], clip["Side"], clip["Candidate"]
        assert hashes[seed, side, variant] == (tape["FinalHash"], len(pads)//12)
        assert tape["FinalHash"] == clip["Hash"] and tape["Seed"] == clip["Seed"]
        assert len(pads) == 12 * clip["Steps"] and 0 <= clip["Seek"] < clip["Steps"]
        if variant == 0:
            tapes[seed, side] = (tape, pads)
        elif (seed, side) in tapes:
            original, before = tapes.pop((seed, side))
            assert tape["Config"] == original["Config"]
            left, right = (checkpoints[seed, side, v] for v in (0, variant))
            if variant == 2:
                diff = next(j for j, (a, b) in enumerate(zip(before, pads)) if a != b)
                assert tape["Second"] == original["Second"]
                shots = [next(a for a in rec["Game"]["Match"]["Shots"][1-side]
                              if a["Kind"] == "super" and a["Step"] < diff // 12 <= a["EndStep"])
                         for rec in (left, right)]
                assert all(shots[0][k] == shots[1][k] for k in ("Step", "Super", "Player", "KeeperY"))
                outcomes = tuple(a["Outcome"] for a in shots)
                assert outcomes.count("goal") == 1 and set(outcomes) & {"catch", "parry"}
                pairs_checked["save" if outcomes[0] == "goal" else "concede"] += 1
            else:
                assert any(a["Goal"] >= 0 and a["Player"] % 2 == side and
                           all(a[k] == b[k] for k in ("Player", "Step", "Pressure")) and
                           b["Receiver"] >= 0 and b["Receiver"] != b["Player"] and b["Receiver"] % 2 == side
                           for a in left["Exits"] for b in right["Exits"])
                pairs_checked["pass"] += 1
    assert not tapes and pairs_checked == {"save": 1, "concede": 1, "pass": 1}
    print(len(hashes), "games,", len(run["replays"]), "replays")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--archive", type=Path)
    args = parser.parse_args()
    verify(args.directory, args.archive)
