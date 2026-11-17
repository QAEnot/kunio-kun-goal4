"""Link the git-ignored private inputs of the main checkout into the current git worktree.

Agents working in their own worktree (git worktree / isolated agent sessions) run this once:
  python scripts/link_private.py
Fully ignored folders (Kunio-kun_source, .tools, Mesen2) become directory junctions (Windows) or
symlinks. Folders that also hold a tracked README.md (research/roms, research/traces) get hard links
of their ignored files instead (same volume, no copy). The source is the main checkout (the first
entry of `git worktree list`). Nothing private is ever staged: all targets are git-ignored.
Re-run after new captures appear in the main checkout.
"""
import os
import subprocess
import sys
from pathlib import Path

FOLDERS = ["Kunio-kun_source", ".tools", "Mesen2"]
FILE_FOLDERS = ["research/roms", "research/traces"]


def main() -> None:
    here = Path(subprocess.check_output(["git", "rev-parse", "--show-toplevel"], text=True).strip())
    listing = subprocess.check_output(["git", "worktree", "list", "--porcelain"], text=True)
    main_root = Path(listing.splitlines()[0].split(" ", 1)[1])
    if here.resolve() == main_root.resolve():
        print("This is the main checkout; nothing to link.")
        return
    for rel in FOLDERS:
        source, target = main_root / rel, here / rel
        if not source.exists() or target.exists():
            print(f"skip {rel}")
            continue
        if os.name == "nt":
            subprocess.check_call(["cmd", "/c", "mklink", "/J", str(target), str(source)], stdout=subprocess.DEVNULL)
        else:
            target.symlink_to(source, target_is_directory=True)
        print(f"linked {rel}")
    for rel in FILE_FOLDERS:
        count = 0
        for source in (main_root / rel).rglob("*"):
            if source.is_dir() or source.name == "README.md":
                continue
            target = here / rel / source.relative_to(main_root / rel)
            if target.exists():
                continue
            target.parent.mkdir(parents=True, exist_ok=True)
            os.link(source, target)
            count += 1
        print(f"{rel}: {count} files hard-linked")


if __name__ == "__main__":
    sys.exit(main())
