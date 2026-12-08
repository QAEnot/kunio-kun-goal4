# E21.b notes

- `scripts/task.py finish`: NOW.md is no longer written in the worktree. After the merge, NOW.md and TASKS.md are
  regenerated in the main checkout and folded into the merge commit with `commit --amend` (refused when other files
  are staged there).
- Found while doing E21.a: an agent shell whose current directory is inside the worktree keeps the folder locked, so
  `finish` leaves it empty; `task.py clean` removes it later. Run `finish` from the main checkout.
- Not yet verified: this task was finished by the main checkout's previous `task.py` (the fix arrives with the
  merge), so it still made "Board: after E21.b" (0f8e048). The first check is the next task's `finish`.
