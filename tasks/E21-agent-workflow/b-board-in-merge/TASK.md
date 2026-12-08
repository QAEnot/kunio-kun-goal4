---
id: E21.b
title: task.py finish: NOW.md and the board go into the merge commit (no extra board commit)
status: done
estimate: 15m
depends: E21.a
scope: scripts/task.py; tasks/E21-agent-workflow/b-board-in-merge/
owner:
assignee: claude
needs: 
---

# E21.b task.py finish: NOW.md and the board go into the merge commit

## Goal
`finish` makes two commits per task (the task commit and the merge), not three.

## Context
E21.a's own finish wrote tasks/NOW.md in the worktree ("this commit") and again after the merge; the two always
differ, so every finish added a "Board: after <id>" commit (71ec14b).

## Read first
- `scripts/task.py` `cmd_finish`.

## Steps
1. Do not write NOW.md in the worktree; after the merge regenerate NOW.md and TASKS.md in the main checkout and
   amend the merge commit (only when nothing else is staged there).

## Do not
- Do not amend anything but the merge commit `finish` just made.

## Verify
```
python scripts/task.py finish E21.b -m "..." --no-tests --no-client
git log --oneline -3   # task commit and merge, no board commit
```

## Done when
- [ ] Two commits; NOW.md lists E21.b under "Recently merged".
- [ ] `NOTES.md` written.
