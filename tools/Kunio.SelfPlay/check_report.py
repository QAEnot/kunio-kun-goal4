"""Check both sides of the run and measure the three-step planar forecast on checkpoint frames."""
import argparse
import json
import math
from pathlib import Path
import statistics


def check_run(directory, comparison_page=False):
    def records(name):
        return [json.loads(line) for line in (directory / (name + ".jsonl")).read_text(encoding="utf-8").splitlines()]

    training = records("training")
    assert len(training) == 120
    for lane in range(6):
        games = [g for g in training if g["Lane"] == lane]
        assert [g["Round"] for g in games] == list(range(20))
        for game, following in zip(games, games[1:]):
            for side in range(2):
                assert game["Reviews"][side]["Next"] == following["Plans"][side ^ 1]

    run = json.loads((directory / "run.json").read_text(encoding="utf-8"))
    selected = dict(run["candidates"][run["best"]])
    if "release" in run:
        selected["Distribution"] = run["release"]
    aerial = "attacks" in run
    if aerial:
        final = run["attacks"][run["attack"]]
        for key in ("Window", "ShotDelay"):
            selected[key] = final[key]
        assert final == selected
    assert selected == json.loads((directory / "plan.json").read_text(encoding="utf-8"))
    practice = {tuple(g["Match"]["Teams"]) for g in training}
    ratings = run["Strengths"]
    roles = "Tactics" in run["candidates"][run["best"]]
    audit = "Finishing" in run["candidates"][run["best"]]
    if audit:
        for sample in training:
            check_shots(sample["Match"])
    mirrors = any(t["Opponent"] == "mirror" for t in run["Totals"])
    keeper = "Keeping" in run["candidates"][run["best"]]
    sizes = (360, 740, 3648) if keeper else (240, 508 if mirrors else 480, 2160 if roles else 1728)
    if "release" in run:
        sizes += (304 * len(run["releases"]),)
    if aerial:
        sizes += (304 * len(run["attacks"]),)
    if keeper:
        assert run["count"] == len(training) + sum(sizes)
        assert all(g["Plans"][i]["Keeping"] for g in training for i in range(2))
    control = {}
    hashes = {}
    seen = {g["Match"]["Seed"] for g in training}
    final_stage = "finishing" if aerial else "distribution"
    for phase, count in zip(("before", "test", "validation", final_stage), sizes):
        games = records(phase)
        assert len(games) == count
        if keeper:
            seeds = {g["Match"]["Seed"] for g in games}
            if phase != "test":
                assert seeds.isdisjoint(seen)
            seen.update(seeds)
        if keeper and phase in ("validation", final_stage):
            n = len(run["candidates" if phase == "validation" else ("attacks" if aerial else "releases")])
            totals = [[0, 0, -i] for i in range(n)]
            for g in games:
                stats, side = g["Match"]["Stats"], g["Side"]
                diff = stats[side]["Goals"] - stats[1-side]["Goals"]
                row = totals[g["Candidate"]]
                result = (diff > 0) - (diff < 0)
                if aerial:
                    shots = g["Match"]["Shots"]
                    if phase == "validation":
                        skill = sum(s["AerialRecovery"] - 2 * (s["FollowUp"] and s["Outcome"] == "goal")
                                    for s in shots[1-side])
                    else:
                        skill = sum(s["Outcome"] == "goal" for s in shots[side])
                    result = 3 * result + skill
                row[0] += result
                row[1] += diff
            assert -max(totals)[2] == run["best" if phase == "validation" else ("attack" if aerial else "release")]
        if keeper and phase in ("before", "test"):
            controls = {(g["Opponent"], g["Side"], g["Match"]["Seed"], *g["Match"]["Teams"]): g["Match"]
                        for g in games if g["Opponent"] in ("normal", "hard", "fresh")}
            assert len(controls) == 360
            for key, match in controls.items():
                if key[0] in ("hard", "fresh"):
                    hashes[("previous" if phase == "before" else "both", key[2], key[1])] = match["Hash"]
            assert {k[2] for k in controls if k[0] == "fresh"}.isdisjoint(
                {k[2] for k in controls if k[0] != "fresh"})
            if phase == "before":
                control = controls
            else:
                assert controls.keys() == control.keys()
            number = 16 if phase == "before" else 17
            tape = json.loads((directory / f"match-{number}.json").read_text(encoding="utf-8"))
            comparison = [v for k, v in controls.items() if k[:3] == ("hard", 0, 60034 if aerial else 60007)]
            assert len(comparison) == 1 and tape["FinalHash"] == comparison[0]["Hash"]
            if aerial and phase == "test":
                for i in (18, 19):
                    extra = json.loads((directory / f"match-{i}.json").read_text(encoding="utf-8"))
                    assert any(extra["FinalHash"] == match["Hash"] for k, match in controls.items()
                               if k[0] in ("hard", "fresh"))
        if mirrors and phase == "test":
            sides = [(g["Match"]["Teams"][0], g["Side"]) for g in games if g["Opponent"] == "mirror"]
            copies = 5 if keeper else 1
            assert sorted(sides) == [(t, side) for t in range(len(ratings)) for side in range(2) for _ in range(copies)]
            assert len({g["Match"]["Seed"] for g in games if g["Opponent"] == "mirror"}) == len(ratings) * copies
        for a, b in zip(games[::2], games[1::2]):
            assert a["Side"] == 0 and b["Side"] == 1
            assert a["Opponent"] == b["Opponent"] and a["Candidate"] == b["Candidate"]
            assert a["Match"]["Seed"] == b["Match"]["Seed"]
            assert a["Match"]["Teams"] == b["Match"]["Teams"]
            if roles:
                condition = {"rain": "Rain", "sand": "Sand"}.get(a["Opponent"], "Dry")
                assert a["Match"]["Weather"] == b["Match"]["Weather"] == condition
            pair = tuple(a["Match"]["Teams"])
            if mirrors:
                assert (a["Opponent"] == "mirror") == (pair[0] == pair[1])
                if a["Opponent"] == "mirror":
                    assert phase == "test"
                    for game in (a, b):
                        left, right = game["Match"]["First"]
                        assert left["Characters"] == right["Characters"]
            assert (pair in practice) == (phase in ("validation", final_stage))
            values = [ratings[t] for t in pair]
            assert max(values) * 100 <= min(values) * 110
        for game in games:
            if audit:
                check_shots(game["Match"])
            if roles:
                match = game["Match"]
                assert match["Coached"][game["Side"]] == (phase != "before")
                assert not match["Coached"][1 - game["Side"]]
                if match["Weather"] == "Rain":
                    assert match["RainSteps"] > 0
                if match["Weather"] == "Sand":
                    assert match["WindSteps"] > 0
            for team in game["Match"]["Stats"]:
                assert team["Completed"] <= team["Passes"]
                assert len(team["Players"]) == 6
                if roles:
                    assert 0 < team["OpenSteps"]
                    for field in ("ForwardHigh", "LastManHome"):
                        assert 0 <= team[field] <= team["OpenSteps"]
                    for p in team["Players"]:
                        assert p["Catches"] <= p["Saves"]
                        assert p["CloseShots"] <= p["Shots"]
                        assert p["Supers"] + p["PassShots"] <= p["Shots"]
    if aerial and (directory / "variants.json").exists():
        check_variants(directory, run, selected, hashes, comparison_page)
    elif comparison_page:
        raise ValueError("Run --compare with variants.json in this directory first.")
    print("Both learner plans verified across 228 transitions. All evaluation pairs complete.")
    return 19 if aerial else 17 if keeper else 15 if mirrors else 13 if roles else 11


def check_variants(directory, run, selected, hashes, comparison_page):
    data = json.loads((directory / "variants.json").read_text(encoding="utf-8"))
    assert data["GameplayHash"] == run["GameplayHash"]
    old, defence, attack, both = data["plans"]
    assert selected == both
    for key in old:
        assert defence[key] == (both if key in ("AirLead", "AirOffset", "AirPass") else old)[key]
        assert attack[key] == (both if key in ("Window", "ShotDelay") else old)[key]
    matches = {}
    for row in data["rows"]:
        key = row["Version"], row["Seed"], row["Side"]
        assert key not in matches
        matches[key] = row
        assert 0 <= row["FollowUpGoals"] <= row["FollowUps"] <= row["Parries"]
        assert 0 <= row["Recoveries"] <= row["Parries"]
    assert len(matches) == 1920
    for base in data["schedules"]:
        for seed in range(base, base + 60):
            assert len({tuple(matches[label, seed, side]["Teams"]) for label in data["labels"]
                        for side in range(2)}) == 1
    assert len(hashes) == 480
    assert all(matches[key]["Hash"] == value for key, value in hashes.items())
    if comparison_page:
        teams = json.loads((directory / "rosters.json").read_text(encoding="utf-8"))
        payload = json.dumps({"teams": [t["Team"] for t in teams], "rows": data["rows"]}, separators=(",", ":"))
        template = Path(__file__).with_name("Compare.html").read_text(encoding="utf-8")
        with (directory / "compare.html").open("x", encoding="utf-8") as page:
            page.write(template.replace("__COMPARISON__", payload.replace("<", r"\u003c")))
    print("All 1,920 comparison games paired. All 480 overlapping match hashes reproduced.")


def check_shots(match):
    shots = match["Shots"]
    for side, attempts in enumerate(shots):
        stats = match["Stats"][side]
        assert len(attempts) == stats["Shots"]
        assert sum(a["Kind"] == "super" for a in attempts) == stats["Supers"]
        direct = sum(a["Outcome"] == "goal" for a in attempts)
        own = sum(a["Outcome"] == "ownGoal" for a in shots[1-side])
        assert direct + own + match["GoalsWithoutShot"][side] == stats["Goals"]
        for a in attempts:
            if "AerialRecovery" in a:
                nxt = a["NextPlayer"]
                if nxt >= 0:
                    assert a["Outcome"] == "parry" and nxt < 12
                    assert 0 < a["NextStep"] - a["EndStep"] <= 40
                assert a["AerialRecovery"] == (0 <= nxt < 10 and nxt % 2 != side and a["NextHeight"] > 0)
            assert a["Step"] <= a["EndStep"] < match["Steps"]
            assert a["Outcome"] != "pending" and a["Side"] == side
            assert a["HighGoal"] == (a["Outcome"] == "goal" and 24 <= a["EndZ"] < 48)
            assert match["First" if a["Half"] == 1 else "Second"][side]["Characters"][a["Player"] // 2] == a["Character"]


def errors(frames):
    # Diagnostic using recorded field pixels. This measures extrapolation, not the
    # controller's vision, timing, action success, or a full ball-physics model.
    for i in range(1, len(frames) - 3):
        window = frames[i-1:i+4]
        if any(f[4] >= 0 or f[1:4] != frames[i][1:4] for f in window):
            continue
        points = [f[41:43] for f in window]
        if any(not (112 <= x <= 912 and 48 <= y <= 348) for x, y in points):
            continue
        if any(math.dist(a, b) > 48 for a, b in zip(points, points[1:])) or math.dist(*points[:2]) < 2:
            continue
        x, y = points[1]
        forecast = (min(912, max(112, x + 3 * (x - points[0][0]))),
                    min(348, max(48, y + 3 * (y - points[0][1]))))
        yield math.dist(points[1], points[-1]), math.dist(forecast, points[-1])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--comparison-page", action="store_true", help="Create compare.html from verified variants.json")
    args = parser.parse_args()
    directory = args.directory
    checkpoints = check_run(directory, args.comparison_page)
    windows = []
    for number in range(1, checkpoints + 1):
        page = (directory / f"match-{number}.html").read_text(encoding="utf-8")
        data = json.loads(page.split('id="data">', 1)[1].split('</script>', 1)[0])
        frames = data["frames"]
        if checkpoints >= 13:
            assert data["highlights"]
            assert all(0 <= h["index"] < len(frames) and 0 <= h["player"] < 12 for h in data["highlights"])
        assert frames[0][1] == 1 and frames[-1][1] == 2 and frames[-1][0] == 0
        windows.extend(errors(frames))
    now, predicted = zip(*windows)
    print(f"{len(windows)} moving loose-ball windows, 3-step median planar error "
          f"{statistics.median(now):.2f} px stationary vs {statistics.median(predicted):.2f} px extrapolated")


if __name__ == "__main__":
    main()
