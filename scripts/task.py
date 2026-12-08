"""One-command task lifecycle for agents (E21.a): worktree, claim, quiet tests, finish, merge, cleanup.

  python scripts/task.py start <id> [--agent claude]
      worktree .worktrees/<id> on branch task/<id>, private files linked, card claimed (in-progress, owner);
      prints the files to read (card, group, epic context).
  python scripts/task.py test <Project> [<filter>]
      quiet `dotnet test -c Release` of tests/<Project> in the current checkout; prints the result lines only.
      A filter without '=' or '~' is a list of class/method name parts: "Fill|Wide" means
      "FullyQualifiedName~Fill|FullyQualifiedName~Wide".
  python scripts/task.py finish <id> -m "<summary>" [--test <Project>[:<filter>]]... [--no-tests] [--no-client]
                                     [--co-author "Name <mail>"] [--agent claude]
      in the worktree: tests, NOTES.md present, card done, TASKS.md regenerated, board checked, commit
      "<id>: <summary>"; in the main checkout: merge --no-ff with tasks/NOW.md and TASKS.md refreshed in the merge
      commit, worktree and branch removed,
      and when src/ or godot/ changed the client is rebuilt and smoke-tested (scripts/Test-GodotClient.ps1).
  python scripts/task.py now [--agent claude]
      rewrites the generated part of tasks/NOW.md (recent merges, in progress, ready, waiting on the developer).
  python scripts/task.py clean
      removes leftover empty folders under .worktrees/ and deletes merged task/* branches (git branch -d only).

Every step stops at the first failure and says what is left to do; nothing is reset, cleaned or force-deleted.
"""
import argparse
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(HERE / "scripts"))
import tasks as board  # noqa: E402

NOW_MARK = "<!-- generated below by: python scripts/task.py now -->"
SHARED = {"TASKS.md", "tasks/NOW.md"}


def run(args, cwd, check=True, capture=True):
    # stderr apart: git prints warnings there (CRLF notes about the developer's files) that are not output.
    r = subprocess.run(args, cwd=cwd, text=True, encoding="utf-8", errors="replace",
                       stdout=subprocess.PIPE if capture else None, stderr=subprocess.PIPE if capture else None)
    if check and r.returncode != 0:
        out = ((r.stdout or "") + (r.stderr or "")).strip()
        fail(f"{' '.join(map(str, args))} failed (exit {r.returncode})" + (f"\n{out[-3000:]}" if out else ""))
    return r


def git(cwd, *args, check=True):
    return run(["git", *args], cwd, check=check)


def fail(message):
    print(f"FAIL: {message}")
    sys.exit(1)


def main_checkout() -> Path:
    listing = git(HERE, "worktree", "list", "--porcelain").stdout
    return Path(listing.splitlines()[0].split(" ", 1)[1])


def worktree_of(main: Path, task_id: str) -> Path:
    return main / ".worktrees" / task_id


def card_path(root: Path, task_id: str) -> Path:
    by_id, _ = load_board(root)
    item = by_id.get(task_id)
    if not item or not item["leaf"]:
        fail(f"no leaf task {task_id} under {root / 'tasks'}")
    return root / item["path"].relative_to(board.ROOT)


def load_board(root: Path):
    board.ROOT, board.TASKS, board.BOARD = root, root / "tasks", root / "TASKS.md"
    return board.load()


def set_front(path: Path, **values):
    """Change front matter keys in place, keeping the file's line endings."""
    with open(path, encoding="utf-8", newline="") as f:
        text = f.read()
    end = text.index("\n---", 3)
    head, rest = text[:end], text[end:]
    for key, value in values.items():
        head, n = re.subn(rf"(?m)^{key}:[^\r\n]*", f"{key}: {value}".rstrip(), head)
        if n != 1:
            fail(f"{path}: front matter key '{key}' not found once")
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(head + rest)


# ---------------------------------------------------------------- tests

def dotnet(main: Path) -> Path:
    exe = main / ".tools" / "dotnet" / "dotnet.exe"
    if not exe.exists():
        fail(f"local SDK not found: {exe}")
    return exe


def expand_filter(spec: str) -> str:
    if not spec or "=" in spec or "~" in spec:
        return spec
    return "|".join(f"FullyQualifiedName~{part.strip()}" for part in spec.split("|") if part.strip())


def run_tests(cwd: Path, project: str, spec: str) -> bool:
    main = main_checkout()
    exe = dotnet(main)
    args = [str(exe), "test", f"tests/{project}", "-c", "Release", "--nologo", "-v", "q",
            "--logger", "console;verbosity=normal"]
    flt = expand_filter(spec)
    if flt:
        args += ["--filter", flt]
    env = dict(os.environ, DOTNET_ROOT=str(exe.parent), DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_CLI_UI_LANGUAGE="en",
               VSLANG="1033")
    r = subprocess.run(args, cwd=cwd, text=True, encoding="utf-8", errors="replace", env=env,
                       stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    lines = (r.stdout or "").splitlines()
    keep = [l for l in lines if re.search(r"\berror\b|No test matches", l)]
    totals = {}
    for l in lines:                                     # the logger's summary: Total tests / Passed / Failed / Skipped / Total time
        m = re.match(r"^\s*(Total tests|Passed|Failed|Skipped|Total time):\s*(.+)$", l)
        if m:
            totals[m.group(1)] = m.group(2).strip()
    label = f"{project}" + (f" [{spec}]" if spec else "")
    summary = ", ".join(f"{k.lower()} {totals[k]}" for k in ("Total tests", "Passed", "Failed", "Skipped", "Total time") if k in totals)
    if r.returncode == 0 and totals.get("Total tests", "0") != "0" and not any("No test matches" in l for l in keep):
        print(f"tests {label}: {summary}")
        return True
    if summary:
        print(f"tests {label}: {summary}")
    print(f"tests {label}: FAILED (exit {r.returncode})")
    details = []
    for n, line in enumerate(lines):                    # each failed test: name, error message, first own stack line
        if not re.match(r"^\s*Failed \S", line):
            continue
        details.append(line.strip())
        block = lines[n + 1:n + 14]
        for m, b in enumerate(block):
            if "Error Message:" in b:
                message = []
                for x in block[m + 1:]:
                    if "Stack Trace:" in x or len(message) == 3:
                        break
                    if x.strip():
                        message.append("    " + x.strip()[:200])
                details += message
            elif b.strip().startswith("at ") and "Kunio" in b:
                details.append("    " + b.strip()[:200])
                break
    print("\n".join(details[:80] or keep[-20:] or lines[-60:]))
    return False


# ---------------------------------------------------------------- NOW.md

def now_text(root: Path, agent: str, just_done=None) -> str:
    by_id, items = load_board(root)
    merges = []
    if just_done:
        merges.append(f"- {just_done[0]}: {just_done[1]} (this commit)")
    log = git(root, "log", "--first-parent", "-n", "40", "--format=%cs %s").stdout.splitlines()
    for line in log:
        m = re.match(r"(\S+) Merge ([^:]+): (.*)", line)
        if m and len(merges) < 6:
            merges.append(f"- {m.group(2)}: {m.group(3)} ({m.group(1)})")
    in_progress = [i for i in items if i["leaf"] and i.get("status") == "in-progress"]
    ready = [i for i in board.ready(by_id, items) if i.get("assignee", "") in ("", agent)]
    waiting = [i for i in items if i["leaf"] and "user" in i.get("needs", "")
               and i.get("status") not in ("done", "deferred")]

    def row(i):
        rel = i["path"].relative_to(root / "tasks").as_posix()
        return f"- {i['id']} {i.get('estimate', '')}: [{i.get('title', '')}]({rel})"

    out = [NOW_MARK, "", "## Recently merged", *merges, "", "## In progress",
           *([row(i) + f" (owner {i.get('owner') or '?'})" for i in in_progress] or ["- none"]),
           "", f"## Ready for {agent}", *([row(i) for i in ready[:8]] or ["- none"]),
           "", "## Waiting on the developer (needs: user)", *([row(i) for i in waiting] or ["- none"]), ""]
    return "\n".join(out)


def write_now(root: Path, agent: str, just_done=None):
    path = root / "tasks" / "NOW.md"
    manual = path.read_text(encoding="utf-8").split(NOW_MARK)[0].rstrip() + "\n\n" if path.exists() else ""
    path.write_text(manual + now_text(root, agent, just_done), encoding="utf-8")


# ---------------------------------------------------------------- commands

def cmd_start(a):
    main = main_checkout()
    card = card_path(main, a.id)
    front = board.front_matter(card)
    if front.get("status") == "done":
        fail(f"{a.id} is already done")
    wt = worktree_of(main, a.id)
    if wt.exists() and any(wt.iterdir()):
        print(f"worktree exists: {wt}")
    else:
        if wt.exists():
            wt.rmdir()
        exists = git(main, "rev-parse", "--verify", "-q", f"task/{a.id}", check=False).returncode == 0
        git(main, "worktree", "add", "-q", str(wt), *([f"task/{a.id}"] if exists else ["-b", f"task/{a.id}"]))
        run([sys.executable, "scripts/link_private.py"], wt)
    wcard = wt / card.relative_to(main)
    set_front(wcard, status="in-progress", owner=a.agent)
    print(f"worktree: {wt}")
    print(f"read: {wcard}")
    for parent in wcard.parents:
        if parent == wt / "tasks":
            break
        for name in ("GROUP.md", "CONTEXT.md"):
            if (parent / name).exists() and parent != wcard.parent:
                print(f"read: {parent / name}")
    if front.get("depends"):
        print(f"depends (done): {front['depends']}")


def cmd_test(a):
    root = Path(git(Path.cwd(), "rev-parse", "--show-toplevel").stdout.strip())
    sys.exit(0 if run_tests(root, a.project, a.filter or "") else 1)


def cmd_now(a):
    root = Path(git(Path.cwd(), "rev-parse", "--show-toplevel").stdout.strip())
    write_now(root, a.agent)
    print(f"{root / 'tasks' / 'NOW.md'} refreshed")


def remove_worktree(main: Path, task_id: str):
    wt = worktree_of(main, task_id)
    git(main, "worktree", "remove", "--force", str(wt), check=False)
    git(main, "worktree", "prune")
    if wt.exists():
        files = [p for p in wt.rglob("*") if not p.is_dir()]
        if files:
            print(f"left in place (contains {len(files)} files, e.g. {files[0]}): {wt}")
        else:
            shutil.rmtree(wt, ignore_errors=True)  # only empty folders are left here
    if git(main, "branch", "-d", f"task/{task_id}", check=False).returncode != 0:
        print(f"branch task/{task_id} kept (not merged?)")


def cmd_finish(a):
    main = main_checkout()
    wt = worktree_of(main, a.id)
    if not (wt / ".git").exists():
        fail(f"no worktree {wt}")
    branch = git(main, "rev-parse", "--abbrev-ref", "HEAD").stdout.strip()
    if branch.startswith("task/"):
        fail(f"main checkout is on {branch}")
    # 1. tests
    if not a.test and not a.no_tests:
        fail("give --test <Project>[:<filter>] (repeatable) or --no-tests for a docs-only task")
    for spec in a.test:
        project, _, flt = spec.partition(":")
        if not run_tests(wt, project, flt):
            fail("tests failed; nothing committed")
    # 2. card, notes, board
    card = card_path(wt, a.id)
    if not (card.parent / "NOTES.md").exists():
        fail(f"write {card.parent / 'NOTES.md'} first")
    set_front(card, status="done", owner="")
    run([sys.executable, "scripts/tasks.py"], wt)
    check = run([sys.executable, "scripts/tasks.py", "--check"], wt)
    errors = [l for l in check.stdout.splitlines() if l.startswith("error")]
    if errors:
        fail("board check:\n" + "\n".join(errors))
    # 3. commit in the worktree
    git(wt, "add", "-A")
    if git(wt, "diff", "--cached", "--quiet", check=False).returncode != 0:
        message = f"{a.id}: {a.m}" + (f"\n\nCo-Authored-By: {a.co_author}" if a.co_author else "")
        git(wt, "commit", "-q", "-m", message)
    # 4. merge in the main checkout
    r = git(main, "merge", "--no-ff", "-q", "-m", f"Merge {a.id}: {a.m}", f"task/{a.id}", check=False)
    if r.returncode != 0:
        conflicts = set(git(main, "diff", "--name-only", "--diff-filter=U").stdout.split())
        if conflicts and conflicts <= SHARED:
            write_now(main, a.agent)
            run([sys.executable, "scripts/tasks.py"], main)
            git(main, "add", *sorted(conflicts))
            git(main, "commit", "-q", "--no-edit")
        else:
            git(main, "merge", "--abort", check=False)
            fail(f"merge conflict in {sorted(conflicts) or r.stdout.strip()}; merge aborted, worktree kept")
    merge_head = git(main, "rev-parse", "HEAD").stdout.strip()
    merged_files = git(main, "diff", "--name-only", f"{merge_head}^1", merge_head).stdout.split()
    # 5. NOW.md and the board as of the merge (recent merges include this one), folded into the merge commit
    write_now(main, a.agent)
    run([sys.executable, "scripts/tasks.py"], main)
    changed = git(main, "status", "--porcelain", "--", *SHARED).stdout.strip()
    if changed:
        git(main, "add", "--", *SHARED)
        staged = set(git(main, "diff", "--cached", "--name-only").stdout.split())
        if not staged <= SHARED:
            fail(f"main checkout has other staged files {sorted(staged - SHARED)}; board left staged, commit it by hand")
        git(main, "commit", "-q", "--amend", "--no-edit")  # our own merge commit, not pushed yet
    head = git(main, "log", "-1", "--format=%h %s").stdout.strip()
    print(f"merged: {head}")
    # 6. cleanup
    remove_worktree(main, a.id)
    # 7. client
    if not a.no_client and any(f.startswith(("src/", "godot/")) for f in merged_files):
        r = run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                 "scripts/Test-GodotClient.ps1"], main, check=False)
        print("\n".join(l for l in r.stdout.splitlines() if "KUNIO" in l or "failed" in l.lower()))
        if r.returncode != 0:
            fail("client build or smoke failed (the merge stays; fix in a new task)")
        print("client: rebuilt, smoke ok")
    print(f"done: {a.id}")


def cmd_clean(a):
    main = main_checkout()
    git(main, "worktree", "prune")
    registered = {Path(l.split(" ", 1)[1]).resolve() for l in git(main, "worktree", "list", "--porcelain").stdout.splitlines()
                  if l.startswith("worktree ")}
    root = main / ".worktrees"
    for d in sorted(root.iterdir()) if root.exists() else []:
        if d.is_dir() and d.resolve() not in registered:
            if any(not p.is_dir() for p in d.rglob("*")):
                print(f"kept (has files): {d}")
            else:
                shutil.rmtree(d, ignore_errors=True)
                print(f"removed empty: {d}")
    current = git(main, "rev-parse", "--abbrev-ref", "HEAD").stdout.strip()
    for b in git(main, "branch", "--merged", current, "--format=%(refname:short)").stdout.split():
        if b.startswith("task/") and git(main, "branch", "-d", b, check=False).returncode == 0:
            print(f"deleted merged branch {b}")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    s = sub.add_parser("start"); s.add_argument("id"); s.add_argument("--agent", default="claude")
    s.set_defaults(fn=cmd_start)
    t = sub.add_parser("test"); t.add_argument("project"); t.add_argument("filter", nargs="?")
    t.set_defaults(fn=cmd_test)
    f = sub.add_parser("finish"); f.add_argument("id"); f.add_argument("-m", required=True)
    f.add_argument("--test", action="append", default=[]); f.add_argument("--no-tests", action="store_true")
    f.add_argument("--no-client", action="store_true"); f.add_argument("--co-author", default="")
    f.add_argument("--agent", default="claude"); f.set_defaults(fn=cmd_finish)
    n = sub.add_parser("now"); n.add_argument("--agent", default="claude"); n.set_defaults(fn=cmd_now)
    c = sub.add_parser("clean"); c.set_defaults(fn=cmd_clean)
    a = p.parse_args()
    a.fn(a)


if __name__ == "__main__":
    main()
