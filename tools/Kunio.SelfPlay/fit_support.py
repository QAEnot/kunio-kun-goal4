"""Learn an outfield support depth from manually reviewed second chances.

Run on the private player-reviews directory. Output contains no names or video.
"""
from collections import defaultdict
import csv
import json
from pathlib import Path
from statistics import median
import sys

# Goal timestamps, not individual goal credits. A rising return or a save
# followed by a second contest in the area is explicit in the review.
RETURNS = {
    "vk292": "14:43 37:42 39:27 53:26 1:09:31 1:21:22",
    "20261219": "12:48 35:15 57:27 1:00:29",
    "20261212": "22:22 28:00 34:36 42:06 44:29 46:51 54:13 1:15:07 1:27:46 1:37:01",
}


def fit(directory):
    data = json.loads((directory / 'dataset.json').read_text(encoding="utf-8-sig"))
    keepers = {(a["series"], a["number"]) for p in data["players"]
               for a in p["appearances"] if a["role"] == "Вратарь"}
    samples = defaultdict(lambda: defaultdict(dict))
    with (directory / "positions.csv").open(encoding="utf-8-sig") as positions:
        for row in csv.DictReader(positions, delimiter=";"):
            series, shirt = row["series"], int(row["number"])
            if (series, shirt) in keepers:
                continue
            frames = samples[series, int(row["game"]), "odd" if shirt % 2 else "even"]
            frames[float(row["seconds"])][shirt] = float(row["depth_pct"]) * 8

    # Each goal has one vote. Use the runner behind the highest outfield
    # marker while the play develops, before the final touch and celebration.
    events = []
    for series, times in RETURNS.items():
        for time in times.split():
            goal, = (c for c in data["clips"] if c["series"] == series and c["time"] == time)
            frames = samples[series, goal["game"], goal["side"]]
            depths = [sorted(players.values())[-2] for t, players in frames.items()
                      if 2 <= goal["seconds"] - t <= 4 and len(players) >= 3]
            events.append(dict(series=series, time=time, samples=len(depths),
                               depth=round(median(depths)) if depths else None))
    # Median across recordings prevents the most frequently labelled
    # keeper or match from setting the target for the entire policy.
    centres = {s: round(median(e["depth"] for e in events if e["series"] == s
                               and e["depth"] is not None)) for s in RETURNS}
    return dict(events=events, bySeries=centres, supportDepth=median(centres.values()))


def fit_space(path, candidate):
    """Split the chance of a goal after the slower finish by space at reception.

    The label is a scoring shot released within 100 steps, including follow-ups.
    No names, difficulty label or hidden engine values enter the split.
    """
    samples = []
    with path.open(encoding="utf-8-sig") as games:
        for line in games:
            row = json.loads(line)
            game = row["Game"]
            if game["Candidate"] != candidate:
                continue
            side = game["Side"]
            shots = game["Match"]["Shots"][side]
            for start in row["Openings"]:
                if start["Side"] != side or start["Choice"] != 0 or start["Pressure"] < 0:
                    continue
                if start.get("Finish", 0) != 0:
                    raise ValueError("Fit on practice games without the pressure override.")
                goal = any(0 < shot["Step"] - start["Step"] <= 100 and shot["Outcome"] == "goal"
                           for shot in shots)
                samples.append((start["Pressure"], goal))

    def leaf(rows):
        successes = sum(goal for _, goal in rows)
        return dict(n=len(rows), goals=successes, error=successes * (1 - successes / len(rows)))

    values = sorted({x for x, _ in samples})
    splits = []
    for lo, hi in zip(values, values[1:]):
        threshold = (lo + hi + 1) // 2
        tight = [s for s in samples if s[0] < threshold]
        open_lane = [s for s in samples if s[0] >= threshold]
        if min(len(tight), len(open_lane)) * 10 < len(samples):
            continue
        left, right = leaf(tight), leaf(open_lane)
        if left['goals'] * right['n'] < right['goals'] * left['n']:
            splits.append(dict(error=left["error"] + right["error"], runUpSpace=threshold,
                               tight=left, open=right))
    if not splits:
        raise ValueError("Insufficient evidence for a run-up threshold.")
    return min(splits, key=lambda x: x["error"])


if __name__ == "__main__":
    result = fit(Path(sys.argv[1]))
    if len(sys.argv) > 2:
        result['pressure'] = fit_space(Path(sys.argv[2]), int(sys.argv[3]))
    print(json.dumps(result, indent=2))
