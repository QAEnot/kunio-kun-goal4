# E21.b notes

- `scripts/task.py finish`: NOW.md is no longer written in the worktree. After the merge, NOW.md and TASKS.md are
  regenerated in the main checkout and folded into the merge commit with `commit --amend` (refused when other files
  are staged there).
- Found while doing E21.a: an agent shell whose current directory is inside the worktree keeps the folder locked, so
  `finish` leaves it empty; `task.py clean` removes it later. Run `finish` from the main checkout.
- Verified by finishing this task with the script: see `git log` (task commit + merge, no "Board: after").
