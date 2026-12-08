---
id: E21.a
title: scripts/task.py (start, test, finish, now, clean), tasks/NOW.md, docs/DECISIONS.md
status: done
estimate: 60m
depends: 
scope: scripts/task.py; tasks/NOW.md; docs/DECISIONS.md; tasks/README.md; tasks/ASSIGNMENTS.md; tasks/TEMPLATE.md; AGENTS.md; tasks/E21-agent-workflow/
owner:
assignee: claude
needs: 
---

# E21.a scripts/task.py, tasks/NOW.md, docs/DECISIONS.md

## Goal
A task takes two commands of overhead (`task.py start`, `task.py finish`) instead of about ten; test, build and smoke
output is a few lines; a new session learns the current state from `tasks/NOW.md` and the developer's decisions from
`docs/DECISIONS.md`.

## Context
Per task the agent ran by hand: worktree add, link_private, claim, tasks.py, --check, commit, merge, worktree remove
(often left an empty folder: Permission denied), branch -d, client build, smoke. Worktrees and branches piled up (27 and
79 on 2026-12-08). Developer decisions lived in chat summaries and scattered cards. `ASSIGNMENTS.md` still showed the
2026-11-19 split.

## Read first
- `scripts/tasks.py`, `scripts/link_private.py`, `scripts/Test-GodotClient.ps1`.
- `tasks/README.md` ("Working on a task"), `tasks/ASSIGNMENTS.md`.

## Steps
1. `scripts/task.py` with `start`, `test`, `finish`, `now`, `clean` (doc string at the top).
2. `tasks/NOW.md`: a hand-written head (focus, open questions) and a generated tail (`task.py now`, also run by `finish`).
3. `docs/DECISIONS.md`: dated developer decisions by topic, with links to the cards that hold the full text.
4. `AGENTS.md`: a "Session start" section; `tasks/README.md`: the commands; `ASSIGNMENTS.md`: the current split.

## Do not
- Do not reset, clean or force-delete anything from the script; `branch -d` only.
- Do not change `scripts/tasks.py` behaviour.

## Verify
```
python scripts/task.py --help
python scripts/task.py test Game.Core.Tests "MatchConfig"
python scripts/task.py now && python scripts/tasks.py --check
python scripts/task.py finish E21.a -m "..." --no-tests --no-client   # the task finishes itself
```

## Done when
- [ ] The commands above work; E21.a was finished by `task.py finish`.
- [ ] `NOTES.md` written.
