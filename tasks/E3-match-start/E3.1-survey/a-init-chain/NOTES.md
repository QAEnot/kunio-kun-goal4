# E3.1.a — startup chain survey

Completed 2026-11-18. Base revision: `4d72904`.

## Files changed

- `research/notes/MATCH_START.md`: target boundary, confirmed callers, RAM write
  inventory, alternate static routes, inherited state and integration limits.
- `probe_start.lua`: menu-only read-only Mesen boundary/write probe.
- `Invoke-StartProbe.ps1`: pinned-version/hash checks, portable zero-power-RAM
  profile, non-overwriting runner, private evidence metadata.
- `verify_start.py`: ROM instruction anchors and full 2 KiB boundary reconstruction.
- This task's `TASK.md`: done; scope explicitly includes the E3.3 cards required
  by its original Goal (the original scope omitted that directory).
- `E3.3-init-port/GROUP.md` and seven disjoint task cards a/b/c/d/e/f/g; removed
  the blocked placeholder as its instructions require. New port code is planned
  under `src/Game.Core/Start/`; production code was not changed by this survey.

## Confirmed

The default menu route reaches first `07:C478` with screen 0/sub 0 at frame 851.
Last confirmation begins at frame 840, fade ends at 850. Conditions are updated
before field/control and team stats, even at the first half. The terminal menu
display still runs after screen bytes change, before returning to the main loop.
The first kickoff entry precedes kickoff position/pad initialization.

Three independently launched final probes (`default-d/e/f`) produce the same
complete RAM hash. Each logs 3,802 writes to 337 distinct RAM addresses and
reconstructs all RAM at 17 boundaries exactly. No RAM/ROM interventions or
captured start state were used. BA60's literal `LDA $C005` was distinguished
from the real RNG `JSR` sites by an explicit instruction anchor.

## Verification

- `verify_start.py --probes default-d default-e default-f --report
  research/traces/start-survey/report-final.json`: PASS; pinned ROM SHA-256,
  36 instruction anchors, three complete write reconstructions and identical
  2 KiB endpoints. Three real Mesen runner executions exited 0.
- E3.1.b `verify_options.py`: PASS, 35 anchors and option/table constraints.
- Release `ClassicHalfTimeTests.ConditionUpdateMatchesRom`,
  `SecondHalfSetupMatchesRom`, `TeamStatsMatchRom`: 3 passed, 0 skipped,
  24,000 ROM comparisons each (72,000 total).
- `python -m unittest discover -s research/tests -q`: 51 passed.
- `python scripts/tasks.py --check`: exit 0; only existing E2 parent/child scope
  warnings. No overlapping independent E3.3 implementation scopes.
- Initial .NET restore could not fetch NuGet vulnerability metadata (NU1900).
  Retried with command-local `-p:NuGetAudit=false`; no project settings changed.
  Full Release solution run on base 4d72904 passed: Core 384 passed/2 skipped, Oracle 82 passed/1 skipped, Content 23 passed (489 passed, 3 skipped total). Game.Net.Tests contains no tests. The skips do not establish full-match acceptance or networking.

## Unresolved and handoff

Only the default zero-selection startup route is dynamically proved. Alternate
97C3, bit-6 and other menu/mode branches need menu-only references before being
offered as byte-accurate factory profiles. Most RAM is inherited from earlier
menus/boot; matching complete endpoints does not justify a hardcoded RAM literal
or a zero-filled factory. E3.3.e owns that seed/inheritance investigation.

E3.2 options/API and E3.4 capture preparation are now dependency-ready. E3.4's
final comparison must wait for a verified builder, although recording references
can precede it. E3.3.a/b/d/e/g can start independently after this survey is merged;
c waits for b and f waits for the profile, components and E3.2 API. Recommend
starting a (small verified defaults port) and prioritizing e before claiming a
complete `NewMatch`. Full-match gameplay acceptance remains outside this survey.

Private raw snapshots, write CSVs, JSON report and test logs live in ignored
`research/traces/start-survey/`. Never commit their contents or ROM assets.
