---
id: E3.3.c
title: Port match reset and initial rain parameter
status: done
estimate: 45m
depends: E3.3.b
scope: src/Game.Core/Start/ClassicStartReset.cs; tests/Game.Core.Tests/Start/ClassicStartResetTests.cs; tasks/E3-match-start/E3.3-init-port/c-match-reset/
owner:
needs: rom
---

# E3.3.c

Read `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`, this group's GROUP.md,
root AGENTS.md and tasks/README.md before claiming. Addresses are source banks.

## Goal and acceptance

Port 05:BB47..BB79: scores, half/side counters, puddle selector and rain initialization. Compose ClassicStartEnvironment for the exact mode-dependent B9C4 branch. Preserve BB7A indexing and RNG advance/sign; do not copy $0603 from a running match. Differential-test BB47 across mode families, legal weather and seeded states, checking all non-stack RAM and accepted/rejected case counts. The normal menu path invokes BB47 more than once; expose the routine without deciding a fake global call schedule.

## Finish

Record evidence, changed files, supported and unsupported paths, test commands/results
and follow-ups in NOTES.md. Run `python scripts/tasks.py --check` and `git diff --check`.
Only commit after the relevant checks pass. Keep private ROM/snapshots/traces ignored.
