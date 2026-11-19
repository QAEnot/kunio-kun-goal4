---
id: E3.3.d
title: Compose the verified final gameplay transition
status: done
estimate: 60m
depends:
scope: src/Game.Core/Start/ClassicStartTransition.cs; tests/Game.Core.Tests/Start/ClassicStartTransitionTests.cs; tasks/E3-match-start/E3.3-init-port/d-final-transition/
owner:
needs: rom
---

# E3.3.d

Read `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`, this group's GROUP.md,
root AGENTS.md and tasks/README.md before claiming. Addresses are source banks.

## Goal and acceptance

Implement the simulation portion of 05:929B..92AD using existing ClassicHalfTimeCondition, ClassicSecondHalfSetup, ClassicTeamStats and exact far-wrapper effects. Conditions update even on first-half startup; preserve scratch, RNG and operation order. Do not run ClassicKickoffSetup: target is entry to first screen0/sub0 step. Differential-test the complete 929B entry and compare full non-stack RAM. Investigate the distinct 97C3 options-exit path before supporting it; explicit unsupported branches are preferable to treating bit6 submenu3 as kickoff. Stop before the terminal menu display tail; that is E3.3.g. Document supported entry contracts and baseline inputs.

## Finish

Record evidence, changed files, supported and unsupported paths, test commands/results
and follow-ups in NOTES.md. Run `python scripts/tasks.py --check` and `git diff --check`.
Only commit after the relevant checks pass. Keep private ROM/snapshots/traces ignored.
