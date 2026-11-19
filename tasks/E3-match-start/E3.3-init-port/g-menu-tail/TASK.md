---
id: E3.3.g
title: Port terminal menu side effects before kickoff entry
status: done
estimate: 60m
depends:
scope: src/Game.Core/Start/ClassicStartMenuTail.cs; tests/Game.Core.Tests/Start/ClassicStartMenuTailTests.cs; tasks/E3-match-start/E3.3-init-port/g-menu-tail/
owner:
needs: rom
---

# E3.3.g

Read `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`, this group's GROUP.md,
root AGENTS.md and tasks/README.md before claiming. Addresses are source banks.

## Goal and acceptance

Reproduce terminal 05:90A9..90C6 effects after the final menu selection: cursor 822A/828D, EB8C order, 9194 figures and far14 visibility. Reuse existing internal/public helpers when possible; new implementation must remain in Start/ without modifying shared menu code. Preserve writes to gameplay/animation/scratch RAM even though this is presentation code. Differential-test complete 90A9 calls on valid menu states with a ROM oracle, comparing all non-stack RAM. Account separately for far12 return and NMI wait; do not absorb unexplained inherited bytes or claim these effects are all interrupt-owned.

## Finish

Record evidence, changed files, supported and unsupported paths, test commands/results
and follow-ups in NOTES.md. Run `python scripts/tasks.py --check` and `git diff --check`.
Only commit after the relevant checks pass. Keep private ROM/snapshots/traces ignored.
