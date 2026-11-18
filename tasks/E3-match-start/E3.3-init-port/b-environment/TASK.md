---
id: E3.3.b
title: Port initial environment table selection
status: done
estimate: 60m
depends:
scope: src/Game.Core/Start/ClassicStartEnvironment.cs; tests/Game.Core.Tests/Start/ClassicStartEnvironmentTests.cs; tasks/E3-match-start/E3.3-init-port/b-environment/
owner:
needs: rom
---

# E3.3.b

Read `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`, this group's GROUP.md,
root AGENTS.md and tasks/README.md before claiming. Addresses are source banks.

## Goal and acceptance

Port 05:B9C4..BA8D including BA60 helper and ROM tables through a read-only ClassicPrgRom. Preserve exact arithmetic, branch order and RNG draw count. In particular BA60 is LDA $C005, not JSR: do not add a random call. Cover field/background, ground, weather flags and wetness, including ground 2 rain normalization. Differential-test complete calls on bounded valid team/option states with seeded RNG; compare all non-stack RAM and scratch. No table or asset dump in Git. Explicit weather overrides belong to the later builder profile, not a fabricated change to this routine.

## Finish

Record evidence, changed files, supported and unsupported paths, test commands/results
and follow-ups in NOTES.md. Run `python scripts/tasks.py --check` and `git diff --check`.
Only commit after the relevant checks pass. Keep private ROM/snapshots/traces ignored.
