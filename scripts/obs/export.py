"""Collect the completed games of a minibattle into a per-participant CSV."""
import argparse
from collections import Counter, defaultdict
import csv
import json
from pathlib import Path
from referee import default_folder


def flat(stats, prefix=""):
    for name, count in stats.items():
        key = prefix + name
        if isinstance(count, dict):
            yield from flat(count, key + ".")
        else:
            yield key, count


def totals(folder, series):
    result = defaultdict(Counter)
    for path in sorted(folder.glob("*/*/summary.json")):
        if path.parent.parent.name != series:
            continue
        data = json.loads(path.read_bytes())
        if data["seriesId"] != series or data["status"] != "finished":
            continue
        for row in data["rows"]:
            p = row["participant"]
            team = data["teams"][p["side"]]
            key = (series, data["mode"], team["team"], team["teamId"], team["name"],
                   p["human"], p["player"], p["character"], p["characterName"], p["position"], p["role"])
            result[key].update(dict(flat(row["stats"])))
            result[key]["games"] += 1
    for stats in result.values():
        stats["possessionMs"] = stats["possessionFrames"] * 10_000_000_000 // 600_988_000
    return result


def cell(value):
    # Names can be supplied by network peers or mods. Keep them literal in spreadsheets.
    if isinstance(value, str) and value.lstrip().startswith(("=", "+", "-", "@")):
        return "'" + value
    return value


def export(folder, series, output):
    result = totals(folder, series)
    if not result:
        raise SystemExit("No completed games in this series")
    keys = sorted(next(iter(result.values())))
    with output.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, delimiter=";")
        writer.writerow(["seriesId", "mode", "team", "teamId", "teamName", "human", "player",
                         "character", "characterName", "position", "role", *keys])
        for identity, counts in sorted(result.items()):
            writer.writerow([*map(cell, identity), *(counts[k] for k in keys)])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", nargs="?", type=Path, default=default_folder())
    parser.add_argument("--series", help="series ID (default: current)")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    series = args.series or json.loads((args.folder / "current.json").read_bytes())["seriesId"]
    if len(series) != 32 or any(c not in "0123456789abcdef" for c in series):
        parser.error("Expected a series ID")
    output = args.output or args.folder / series / "players.csv"
    export(args.folder, series, output)
    print(output)
