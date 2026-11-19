"""Task board: builds TASKS.md from tasks/**/TASK.md and GROUP.md and checks it.

  python scripts/tasks.py            # rewrite TASKS.md
  python scripts/tasks.py --check    # validate only (exit 1 on errors), print warnings
  python scripts/tasks.py --ready    # leaf tasks whose dependencies are done and that are free

Front matter (between '---' lines at the top of each file, one 'key: value' per line):
  id        unique, dotted by level: E1, E1.2, E1.2.a
  title     short English title
  status    todo | in-progress | done | blocked | deferred   (TASK.md only; groups are derived)
  estimate  leaf work in minutes, e.g. 45m or 1h (a leaf must be <= 60m; split it otherwise)
  depends   comma-separated task or group ids ('' when none); a group id means all its leaves
  scope     semicolon-separated paths/globs the task may write (leaf only)
  owner     agent or person working on it now ('' when free)
  assignee  agent the coordinator reserved the task for (claude, codex, developer; '' = anyone); see tasks/ASSIGNMENTS.md
  needs     optional: rom, mesen, unity, user (resources the task needs)
"""
import argparse
import fnmatch
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TASKS = ROOT / "tasks"
BOARD = ROOT / "TASKS.md"
STATUSES = ("todo", "in-progress", "done", "blocked", "deferred")
CARD_SECTIONS = ("## Goal", "## Context", "## Read first", "## Steps", "## Do not", "## Verify", "## Done when")
MARK = {"todo": "☐", "in-progress": "◐", "done": "✅", "blocked": "⛔", "deferred": "⏸"}


def front_matter(path: Path) -> dict:
    text = path.read_text(encoding="utf-8")
    m = re.match(r"^---\r?\n(.*?)\r?\n---", text, re.S)
    if not m:
        raise ValueError(f"{path}: missing front matter")
    data = {}
    for line in m.group(1).splitlines():
        if ":" in line:
            key, value = line.split(":", 1)
            data[key.strip()] = value.strip()
    data["path"] = path
    data["leaf"] = path.name == "TASK.md"
    return data


def minutes(estimate: str) -> int:
    m = re.fullmatch(r"(\d+)\s*(m|h)", estimate or "")
    if not m:
        return -1
    return int(m.group(1)) * (60 if m.group(2) == "h" else 1)


def load():
    items = [front_matter(p) for p in sorted(TASKS.rglob("*.md")) if p.name in ("TASK.md", "GROUP.md")]
    return {i["id"]: i for i in items}, items


def children(items, gid):
    prefix = gid + "."
    return [i for i in items if i["id"].startswith(prefix)]


def leaves_of(by_id, items, tid):
    item = by_id[tid]
    return [item] if item["leaf"] else [i for i in children(items, tid) if i["leaf"]]


def status_of(by_id, items, tid):
    item = by_id[tid]
    if item["leaf"]:
        return item.get("status", "todo")
    st = [i.get("status", "todo") for i in children(items, tid) if i["leaf"]]
    if not st:
        return "todo"
    if all(s == "deferred" for s in st):
        return "deferred"
    active = [s for s in st if s != "deferred"]
    if all(s == "done" for s in active):
        return "done"
    if any(s in ("in-progress", "done") for s in active):
        return "in-progress"
    return "todo"


def deps(item):
    return [d.strip() for d in item.get("depends", "").split(",") if d.strip()]


def leaf_deps(by_id, items, leaf):
    result = set()
    for d in deps(leaf):
        if d in by_id:
            result.update(x["id"] for x in leaves_of(by_id, items, d))
    # a leaf also waits for its ancestors' dependencies
    parts = leaf["id"].split(".")
    for k in range(1, len(parts)):
        anc = by_id.get(".".join(parts[:k]))
        if anc:
            for d in deps(anc):
                # a split leaf may depend on its own children; that must not block the children
                if d in by_id and not d.startswith(anc["id"] + "."):
                    result.update(x["id"] for x in leaves_of(by_id, items, d))
    return result


def closure(by_id, items, leaf_id, memo):
    if leaf_id in memo:
        return memo[leaf_id]
    memo[leaf_id] = set()
    out = set()
    for d in leaf_deps(by_id, items, by_id[leaf_id]):
        out.add(d)
        out |= closure(by_id, items, d, memo)
    memo[leaf_id] = out
    return out


def scopes(item):
    return [s.strip() for s in item.get("scope", "").split(";") if s.strip()]


def overlap(a, b):
    for x in a:
        for y in b:
            if x == y or fnmatch.fnmatch(x, y) or fnmatch.fnmatch(y, x) or x.startswith(y.rstrip("*")) or y.startswith(x.rstrip("*")):
                return f"{x} ~ {y}"
    return None


def check(by_id, items):
    errors, warnings = [], []
    seen = set()
    for i in items:
        if i["id"] in seen:
            errors.append(f"duplicate id {i['id']}")
        seen.add(i["id"])
        for d in deps(i):
            if d not in by_id:
                errors.append(f"{i['id']}: unknown dependency {d}")
        if i["leaf"]:
            if i.get("status", "todo") not in STATUSES:
                errors.append(f"{i['id']}: bad status {i.get('status')}")
            est = minutes(i.get("estimate", ""))
            if est < 0:
                errors.append(f"{i['id']}: bad estimate '{i.get('estimate')}'")
            elif est > 60 and i.get("status") not in ("done", "deferred"):
                warnings.append(f"{i['id']}: estimate {est}m > 60m, split it")
            if not scopes(i) and i.get("status") not in ("done", "deferred"):
                warnings.append(f"{i['id']}: no write scope")
            split = i.get("status") == "blocked" and any(c["leaf"] for c in children(items, i["id"]))
            if i.get("status", "todo") in ("todo", "blocked") and not split:
                text = i["path"].read_text(encoding="utf-8")
                missing = [h for h in CARD_SECTIONS if not re.search(r"^" + re.escape(h) + r"\s*$", text, re.M)]
                if missing:
                    warnings.append(f"{i['id']}: card misses {', '.join(missing)} (tasks/README.md, Card format)")
    memo = {}
    open_leaves = [i for i in items if i["leaf"] and i.get("status", "todo") in ("todo", "in-progress", "blocked")]
    for x in range(len(open_leaves)):
        for y in range(x + 1, len(open_leaves)):
            a, b = open_leaves[x], open_leaves[y]
            if a["id"] in closure(by_id, items, b["id"], memo) or b["id"] in closure(by_id, items, a["id"], memo):
                continue
            hit = overlap(scopes(a), scopes(b))
            if hit:
                warnings.append(f"parallel scope overlap {a['id']} / {b['id']}: {hit}")
    return errors, warnings


def ready(by_id, items):
    out = []
    for i in items:
        if not i["leaf"] or i.get("status", "todo") != "todo" or i.get("owner"):
            continue
        if all(by_id[d].get("status") == "done" for d in leaf_deps(by_id, items, i)):
            out.append(i)
    return out


def render(by_id, items):
    leaves = [i for i in items if i["leaf"]]
    active = [i for i in leaves if i.get("status") != "deferred"]
    done = sum(1 for i in active if i.get("status") == "done")
    rdy = {i["id"] for i in ready(by_id, items)}
    lines = [
        "# Задачи и прогресс",
        "",
        "Сгенерировано `python scripts/tasks.py` из `tasks/**/TASK.md` и `GROUP.md`; руками не править.",
        "Правила работы агентов — [tasks/README.md](tasks/README.md).",
        "",
        f"Готово {done} из {len(active)} листовых задач (отложенные не считаются). "
        f"Свободны и готовы к старту: {len(rdy)}.",
        "",
        "Статусы: ✅ готово · ◐ в работе · ☐ не начато · ⛔ заблокировано · ⏸ отложено · ▶ можно брать.",
        "",
        "| ID | Задача | Статус | Оценка | Зависит от | Исполнитель |",
        "| --- | --- | --- | --- | --- | --- |",
    ]
    def key(i):
        return [(0, int(p), "") if p.isdigit() else (1, 0, p) for p in i["id"].split(".")]
    for i in sorted(items, key=key):
        depth = i["id"].count(".")
        st = status_of(by_id, items, i["id"])
        mark = MARK[st] + (" ▶" if i["id"] in rdy else "")
        rel = i["path"].relative_to(ROOT).as_posix()
        title = f"{'&nbsp;' * 4 * depth}[{i.get('title', '')}]({rel})"
        if not i["leaf"]:
            title = f"{'&nbsp;' * 4 * depth}**[{i.get('title', '')}]({rel})**"
        est = i.get("estimate", "") if i["leaf"] else ""
        who = i.get("owner", "") or (f"→ {i['assignee']}" if i.get("assignee") else "")
        lines.append(f"| {i['id']} | {title} | {mark} | {est} | {i.get('depends', '')} | {who} |")
    lines.append("")
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--ready", action="store_true")
    parser.add_argument("--agent", help="with --ready: only tasks assigned to this agent or unassigned")
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    by_id, items = load()
    errors, warnings = check(by_id, items)
    for w in warnings:
        print("warning:", w)
    for e in errors:
        print("error:", e)
    if args.ready:
        for i in ready(by_id, items):
            if args.agent and i.get("assignee", "") not in ("", args.agent):
                continue
            print(f"{i['id']}  {i.get('estimate', ''):>4}  {i.get('title', '')}  ({i['path'].relative_to(ROOT).as_posix()})")
        return
    if errors:
        sys.exit(1)
    if not args.check:
        BOARD.write_text(render(by_id, items), encoding="utf-8")
        print(f"TASKS.md: {len(items)} entries")


if __name__ == "__main__":
    main()
