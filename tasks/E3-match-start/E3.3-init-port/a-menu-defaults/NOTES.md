# E3.3.a - verified menu roster and condition defaults

Completed 2026-11-18. Base revision: `51d5e72`.

## Files

- `src/Game.Core/Start/ClassicStartDefaults.cs`: public routine-level
  `Initialize(ram)` and separate `SelectInitialMenu(ram, rom)` methods.
- `tests/Game.Core.Tests/Start/ClassicStartDefaultsTests.cs`: three ROM
  differential tests, including an oracle stop before menu selection.
- This task's status and evidence notes. No existing production code or shared
  menu files were modified in the task branch.

## Confirmed findings

- 05:86B3..86F4 clears $052A/$052B, fills interleaved rosters $0532..$053D,
  applies the bit-7 team-0 ordering ($053A=3, then $0538=4), sets $054A=$FF,
  conditions $05D5..$05E0 and control bytes $0650..$065B to 8, then tactics
  $05D3/$05D4 to $55. The original write order is preserved.
- This first section leaves $58/$59, mode, RNG, scratch, bank shadows and all
  unrelated RAM untouched. It does not reset the goal scores or create a
  complete match. Those effects belong to separate startup routines.
- 05:86F5..8711 selects a ROM table row by the highest set bit among mode bits
  7, 6 and 5; otherwise it uses row 3, including the high-nibble-zero family.
  It writes only $58/$59. Low difficulty bits do not change this routing.
- The menu table at 05:8712 is read from the user's ROM at runtime, rather than
  embedded. Menu selection is separate from the public first-kickoff boundary.
- Neither section calls another subroutine or writes RAM scratch. CPU-register
  outputs are not part of these span-based APIs; callers compose RAM-level
  routines rather than using an implicit CPU register state.

## Verification

- Release `ClassicStartDefaultsTests`: 3 passed, 0 skipped; 256 modes with the
  original stopped at 86F5, 256 complete continuation calls at 86F5, and 24,000
  complete 86B3 calls on randomized RAM/registers/flags (24,512 comparisons
  total). Every byte except the oracle's two synthetic caller-stack bytes
  $01FC/$01FD is compared, including scratch and the rest of the stack page.
  No hardware-dependent or runaway cases were rejected.
- E2 replay regression: 2 tests passed; all 19/19 steps from six mode captures
  and 275/275 event steps matched. These are hybrid recorded-effect replays,
  not proof that Core can autonomously complete every match.
- Python research suite: 51 passed. Startup/option evidence checkers: 36 and
  35 ROM instruction anchors passed, respectively.
- Full Release solution: Core 393 passed/2 skipped, Oracle 82 passed/1 skipped, Content 23 passed (498 passed, 3 skipped total); Game.Net.Tests has no tests. Task-system validation and whitespace checks passed; only the existing E2 parent/child scope warnings remain.

## Limits and next task

Byte behavior is verified for all 256 mode byte values; this does not establish
that every combination is reachable through the game's menus. Condition and
tactics names follow existing research terminology. Initial environment,
match reset, inherited-state profile and the NewMatch factory remain separate
tasks; no captured RAM literal or new initialization formula was introduced.

Recommended next task: E3.3.b, the literal initial environment selection at
05:B9C4 (including the unusual BA60 fixed-ROM read). E3.3.e can also investigate
the inherited startup profile independently.

Private test logs are in `artifacts/e3-defaults/` and remain ignored. Tests use
the workspace-local .NET SDK with command-local `-p:NuGetAudit=false` for offline
restore; no project/package-audit settings were changed.
