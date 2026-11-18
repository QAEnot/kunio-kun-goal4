---
id: E3.3.a
title: Port menu roster and condition defaults
status: done
estimate: 45m
depends:
scope: src/Game.Core/Start/ClassicStartDefaults.cs; tests/Game.Core.Tests/Start/ClassicStartDefaultsTests.cs; tasks/E3-match-start/E3.3-init-port/a-menu-defaults/
owner:
needs: rom
---

# E3.3.a

Read `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`, this group's GROUP.md,
root AGENTS.md and tasks/README.md before claiming. Addresses are source banks.

## Goal and acceptance

Implement the simulation defaults at 05:86B3..86F4 from MATCH_START.md. Preserve mode-bit-7 roster ordering, score-side counters, $054A, conditions, control bytes and tactics. Keep the subsequent menu-screen selection separate from the public match screen. Expose an explicit routine-level API; do not embed a captured RAM image. Verify against original ROM calls starting at 86B3 including its real continuation, comparing every non-stack RAM byte and documenting scratch/wrapper effects. Exercise all four top-bit families and the high-nibble-zero branch; reproduce E2 replay regression.

## Finish

Record evidence, changed files, supported and unsupported paths, test commands/results
and follow-ups in NOTES.md. Run `python scripts/tasks.py --check` and `git diff --check`.
Only commit after the relevant checks pass. Keep private ROM/snapshots/traces ignored.
