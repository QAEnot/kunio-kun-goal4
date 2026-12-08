---
id: E21.c
title: task.py fixes: git warnings are not conflicts; failing tests show their messages
status: done
estimate: 20m
depends: E21.b
scope: scripts/task.py; tasks/E21-agent-workflow/c-script-fixes/
owner:
assignee: claude
needs: 
---

# E21.c task.py fixes

## Goal
`finish` resolves a merge whose only conflict is TASKS.md even when git prints warnings; `test` shows the failing tests
and their messages.

## Context
E19.f's finish aborted: `git diff --name-only --diff-filter=U` printed a CRLF warning about the developer's
`godot/project.godot` on stderr, which the script read as file names. E19.e's first test failure printed only the
summary line, so the cause needed a second manual run.

## Read first
- `scripts/task.py` `run`, `git`, `run_tests`, `cmd_finish`.

## Steps
1. `run`: keep stderr apart from stdout (show both on failure).
2. `run_tests`: console logger at normal verbosity; on failure print each failed test, its error message and the
   first stack line.

## Do not
- Do not change what `finish` commits or merges.

## Verify
```
python scripts/task.py test Game.Core.Tests "MatchConfig"
python scripts/task.py finish E21.c -m "..." --no-tests --no-client
python scripts/task.py finish E19.f ...   # the merge that failed
```

## Done when
- [ ] E19.f merges through `finish`.
- [ ] `NOTES.md` written.
