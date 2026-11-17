"""Make the private, git-ignored inputs of the main checkout visible in the current git worktree.

  python scripts/link_private.py

Only *files* are hard-linked (research/roms/*.nes, research/traces/*): deleting a hard link never
deletes the data, so removing the worktree is safe. Directories are NOT linked: a junction or
symlink lets `git worktree remove --force` (and other recursive deletes) wipe the main checkout's
folder through the link. Tools that need the large private folders (Kunio-kun_source, .tools,
Mesen2) find them in the main checkout themselves (see research/tools/asm.py and tasks/README.md).
"""
import os
import subprocess
import sys
from pathlib import Path

FILE_FOLDERS = ["research/roms", "research/traces"]


def main_checkout() -> Path:
    listing = subprocess.check_output(["git", "worktree", "list", "--porcelain"], text=True)
    return Path(listing.splitlines()[0].split(" ", 1)[1])


def main() -> None:
    here = Path(subprocess.check_output(["git", "rev-parse", "--show-toplevel"], text=True).strip())
    root = main_checkout()
    if here.resolve() == root.resolve():
        print("This is the main checkout; nothing to link.")
        return
    for rel in FILE_FOLDERS:
        count = 0
        for source in (root / rel).rglob("*"):
            if source.is_dir() or source.name == "README.md":
                continue
            target = here / rel / source.relative_to(root / rel)
            if target.exists():
                continue
            target.parent.mkdir(parents=True, exist_ok=True)
            os.link(source, target)
            count += 1
        print(f"{rel}: {count} files hard-linked")
    print(f"Use the main checkout for the rest: {root / '.tools' / 'dotnet'}, {root / 'Kunio-kun_source'}, {root / 'Mesen2'}")


if __name__ == "__main__":
    sys.exit(main())
