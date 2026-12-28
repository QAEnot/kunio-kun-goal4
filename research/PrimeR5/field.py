"""Audit R5 tactical diagrams using only public positions, score and possession.

This conservative sensitivity analysis deletes goals from the recorded scores.
It cannot predict a replay with changed decisions.
"""
import json
from collections import Counter


FAMILIES = {"restart": "Стандарт", "return": "Добивание", "wide": "Фланг",
            "deep": "Издали", "box": "Вблизи по центру", "inside": "С подхода",
            "other": "Неясный эпизод"}


def read(path):
    html = path.read_text(encoding="utf-8")
    return json.loads(html.split('id="data">', 1)[1].split('</script>', 1)[0])


def depth(row, side):
    return row[41]-112 if side == 0 else 912-row[41]


def at_centre(row):
    return row[41:44] == [512, 193, 0]


def classify(rows, side, goal, lower):
    """Last attacking release, including a first touch or a deflection."""
    start = max(lower + 1, goal - 100)
    launch = None
    for i in range(goal-1, start, -1):
        a, b = rows[i-1:i+1]
        speed = depth(b, side)-depth(a, side)
        if not 4 <= speed <= 40:
            continue
        if a[4] >= 0 and a[4] % 2 == side and b[4] != a[4]:
            launch = i-1
            break
        prior = depth(a, side)-depth(rows[i-2], side)
        if prior >= 3 and speed < prior+5:
            continue
        if any(abs(a[5+3*j]-a[41]) <= 28 and abs(a[6+3*j]-a[42]) <= 19
               for j in range(side, 10, 2)):
            launch = i-1
            break
    if launch is None:
        launch = next((i for i in range(goal-1, start-1, -1)
                       if rows[i][4] >= 0 and rows[i][4] % 2 == side), None)
    if launch is None:
        return "other", max(lower, goal-25)
    r = rows[launch]
    # A previous goal resets the window. Keep the two wings together.
    back = max(lower, launch - 65)
    if any(at_centre(q) or (q[43] == 0 and (q[42] < 51 or q[42] > 345))
           for q in rows[back:launch+1]):
        return "restart", launch
    if any(depth(rows[j], side) >= 666 and depth(rows[j], side)-depth(rows[j+1], side) >= 1
           and depth(rows[j], side)-depth(rows[j-2], side) >= 7
           for j in range(max(back+2, launch-40), launch)):
        return "return", launch
    if abs(r[42]-196) >= 48:
        return "wide", launch
    d = depth(r, side)
    return ("deep" if d < 550 else "box" if d >= 680 else "inside"), launch


def pattern(rows, side, family, step, lower):
    """Mirror top and bottom and ignore names, individual roles and exact timing."""
    if family in ("restart", "other"):
        return family
    before = rows[max(lower, step-20):step+1]
    carried = sum(r[4] >= 0 and r[4] % 2 == side for r in before[-10:])
    wide = max(abs(r[42]-196) for r in before) >= 55
    # Two origins can have the same finish. Include the approach, using
    # only observable events. A possession of three steps is a controlled ball.
    feed = "carry" if carried >= 3 else "cross" if wide else "loose"
    height = "high" if max(r[43] for r in before[-4:]) >= 23 else "low"
    return f"{family}/{feed}/{height}"


def approach(rows, side, step, lower):
    """Approx. 1.8 s of approach. Keep the side of each turn until reflection."""
    if step - lower < 36:
        return []
    return [[depth(r, side), r[42]-196, r[43]] for r in rows[step-36:step+1:9]]


def similar(a, b):
    # Mirror the entire sequence once. A cut across the goal is different
    # from staying in a single channel, even at the same finishing point.
    return bool(a and b and len(a) == len(b)) and any(
        all(abs(x-u) <= 48 and abs(y-sign*v) <= 32 and abs(z-w) <= 22
            for (x,y,z), (u,v,w) in zip(a,b))
        for sign in (-1, 1))


def common_approach(matches):
    paths = [g["path"] for m in matches for g in m["goals"] if g["ours"] and g.get("path")]
    best = None
    for path in paths:
        removed = [sum(g["ours"] and similar(path, g.get("path")) for g in m["goals"]) for m in matches]
        left = sum(m["score"][0]-n > m["score"][1] for n, m in zip(removed, matches))
        # A tie in the number of similar goals uses the more damaging removal.
        if best is None or (sum(removed), -left) > (best["count"], -best["wins"]):
            best = dict(count=sum(removed), wins=left, path=path, analysed=len(paths),
                        matches=sum(n > 0 for n in removed))
    return best


def pressed(row, player):
    """Same proximity test as the Core referee, using diagram positions."""
    x, y, z = row[5+3*player:8+3*player]
    side = player % 2
    if (x-112 if side == 0 else 912-x) > 510 or z > 10:
        return False
    distances = []
    for rival in range(1-side, 10, 2):
        dx, dy = abs(x-row[5+3*rival]), abs(y-row[6+3*rival])
        distances.append(max(dx, dy) + min(dx, dy)//2)
    first, second = sorted(distances)[:2]
    return first <= 32 or (first <= 52 and second <= 84)


def contested(row, side):
    """A field opponent can challenge from alongside or ahead of the ball."""
    for rival in range(1-side, 10, 2):
        x, y = row[5+3*rival:7+3*rival]
        if -8 <= (x-row[41])*(1-2*side) <= 96 and abs(y-row[42]) <= 42:
            return True
    return False


def audit(rows, side):
    """Both teams use the same thresholds and one entry per sustained visit."""
    goals, since = [], 0
    visits = [0, 0]
    tight, finished, converted = [0, 0], [0, 0], [0, 0]
    arrival = None
    attacking = [0, 0]
    possession = [0, 0]
    pressure, lost, kept = [0, 0], [0, 0], [0, 0]
    tested = False
    armed = [True, True]
    dead = False
    for i, b in enumerate(rows):
        if not i or rows[i-1][1] != b[1]:
            since = i
            arrival = None
            tested = False
            dead = False
            armed = [True, True]
            continue
        a = rows[i-1]
        if a[4] != b[4] or at_centre(b):
            tested = False
        if a[2:4] != b[2:4]:
            team = int(b[3] > a[3])
            if arrival and arrival[0] == team and i - arrival[1] <= 120:
                finished[team ^ side] += 1
                converted[team ^ side] += int(arrival[2])
            arrival = None
            family, step = classify(rows, team, i, since)
            route = pattern(rows, team, family, step, since)
            path = approach(rows, team, step, since) if family != "other" else []
            goals.append(dict(ours=team == side, family=family, route=route, step=step, goal=i, score=b[2:4], path=path))
            dead = True
            since = i
            continue
        if at_centre(b):
            dead = False
            arrival = None
            armed = [True, True]
            continue
        if dead or b[0] == 0 or not (100 <= b[41] <= 924 and 48 <= b[42] <= 348):
            arrival = None
            continue
        if arrival and (depth(b, arrival[0]) < 545 or
                        all(r[4] >= 0 and r[4] % 2 != arrival[0] for r in rows[i-2:i+1]) and i >= arrival[1]+3):
            arrival = None
        if b[4] >= 0:
            s = b[4] % 2
            possession[s ^ side] += 1
            if depth(b, s) > 400:
                attacking[s ^ side] += 1
            # Native diagrams lack shot events. Stop on a 75 px advance.
            if not tested and b[4] < 10 and pressed(b, b[4]):
                tested = True
                pressure[s ^ side] += 1
                for r in rows[i+1:i+31]:
                    if r[1:4] != b[1:4] or at_centre(r) or depth(r, s) > depth(b, s)+75:
                        break
                    if r[4] >= 0 and r[4] != b[4]:
                        (kept if r[4] % 2 == s else lost)[s ^ side] += 1
                        break
        for s in (0, 1):
            d = depth(b, s)
            if d < 545:
                armed[s] = True
            if (armed[s] and 620 <= d <= 790 and abs(b[42]-196) <= 81 and b[43] <= 50
                    and 0 < d-depth(a, s) <= 40 and (b[4] < 0 or b[4] % 2 == s)):
                visits[s ^ side] += 1
                arrival = (s, i, contested(b, s))
                tight[s ^ side] += int(arrival[2])
                armed[s] = False
    assert len(goals) == sum(rows[-1][2:4])
    return dict(goals=goals, entries=visits, high=attacking, held=possession,
                tight=tight, converted=converted, finished=finished,
                pressure=pressure, lost=lost, kept=kept, score=rows[-1][2:4][::1-2*side])


def summary(matches):
    counts = Counter(g["family"] for m in matches for g in m["goals"] if g["ours"])
    routes = Counter(g["route"] for m in matches for g in m["goals"] if g["ours"])
    wins = lambda goals: sum(goals(m) > m["score"][1] for m in matches)
    def without(key, value):
        return wins(lambda m: sum(g["ours"] and g[key] != value for g in m["goals"]))
    total = lambda what: [sum(m[what][s] for m in matches) for s in (0,1)]
    ahead = [m for m in matches if m["entries"][0] > m["entries"][1]]
    pressure = {key: total(key) for key in ("pressure", "lost", "kept", "tight", "converted", "finished")
                if all(key in m for m in matches)}
    return dict(n=len(matches), wins=wins(lambda m: m["score"][0]), **pressure,
                draws=sum(m["score"][0]==m["score"][1] for m in matches), score=total("score"),
                more_entries=len(ahead), wins_ahead=sum(m["score"][0] > m["score"][1] for m in ahead),
                entries=total("entries"), high=total("high"), held=total("held"),
                families=dict(counts.most_common()), common=common_approach(matches),
                once=wins(lambda m: len({g["family"] for g in m["goals"] if g["ours"]})),
                unique=wins(lambda m: len({g["route"] for g in m["goals"] if g["ours"]})),
                routes=dict(routes.most_common()),
                without_route={key: without("route", key) for key in routes},
                without={key: without("family", key) for key in counts})


def load_games(folder):
    games = {}
    for p in sorted(folder.glob('v*.html')):
        version, left, right, s = map(int, p.stem[1:].split('-'))
        if (left, right, s) in games:
            raise ValueError(f"Multiple versions in {folder}, use separate output folders")
        games[left, right, s] = audit(read(p)["frames"], s)
    return games


if __name__ == "__main__":
    import sys
    from pathlib import Path
    for arg in sys.argv[1:]:
        data = load_games(Path(arg))
        print(arg, summary(list(data.values())))
        for key, m in data.items():
            print(key, m["score"], m["entries"], m["high"],
                  " ".join(("+" if g["ours"] else "-")+g["family"] for g in m["goals"]))
