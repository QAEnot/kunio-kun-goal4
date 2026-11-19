# E3.3.e.1 notes — native path from power-on to the first kickoff

## Method
- `probe_coverage.lua` + `Invoke-CoverageProbe.ps1` (pinned Mesen 2.1.1+137ae7ce, ROM sha256 39dac1bf…; read-only, no
  savestate, power-on): records every executed PRG ROM offset with the `$58/$59` where it first ran, and the
  sequence of screens. Private outputs: `research/traces/start-survey/cov-*.{screens,pcs}.txt` (git-ignored).
- Runs: `cov-default` (P1 A+Start 8 of 120 frames, the E3.1.a route; stops at 07:C478 with `$58 = $59 = 0`) and
  `cov-random-1..4` (seeded random single buttons or A+Start every 10 frames, 12 000 frames, no stop).
- `analyze_coverage.py` merges runs: every executed JSR target in banks 01/02/03/05/07, its static size
  (`asm.py reach`), and whether `src/` mentions the address (a hint only). Output of the five runs:
  `coverage-analysis.txt` (addresses and sizes only, no ROM bytes).

## Default route (cov-default, frame of the change)
`00/00` power-on → 16 `01/00` → 35 `01/01` → 205 `01/02` → 217 `01/0B` → 237 `01/03` → 268 `01/08` → 280 `01/09`
→ 308 `01/0A` → 362 `02/00` → 391 `02/01` → 397 `02/81` → 490 `02/0E` → 491 `02/02` → 496 `02/82` → 610 `02/03`
→ 614 `02/83` → 730 `02/04` → 734 `02/84` → 850 `00/00` → 851 kickoff entry. Same end frame as E3.1.a / E3.3.e.

## Reached with other inputs (random runs)
Screen 2 sub-screens 5, 6, 8, B (and `$85/$86/$88/$8B`), and matches (`00/01..0A`). Not reached by the probes:
screen 2 subs 7, 9, A, C, D, F (7..B, D, F are the ported half-time menus; C shares 05:A778 with D) and title subs
4..7 (attract demo, ≈1700 idle frames, E2.2).

## Dispatchers (static)
- Screen 1: 07:C25D = far `$18` → 02:8000 `JMP AA6B`; `$59` table 02:AA70: 0 AA88, 1 AAD9, 2 AB78, 3 ABDE, 4 ABFE,
  5/8 AC43, 6/9 ACA9, 7/A ACBD, B ABCE.
- Screen 2: far `$12` → 05:8055, table 05:805A (`$59` & $7F): 0 8083 (`$59` := 1), 1 8338, 2 871A, 3 8DBC, 4 8FF9*,
  5 8ABE, 6 9357, 7 97F5*, 8 A0E0*, 9 8893*, A A281*, B A576*, C/D A778*, E B2B2, F B47C* (* ported in Core).
- Power-on: 07:FD8F..FE0D (seed from power-on RAM) → C3D4..C477 → main loop C478 (Core starts here).

## Inventory (not ported; new instructions = reachable code not shared with already ported handlers)
| Leaf | Routines | Size | On default route |
|---|---|---|---|
| E3.3.e.1.a power-on | 07:FD8F..FE0D, C3D4..C477; EF64, EF54, EF0A, ED39, D036, ECEB, EF14, EF27, EF3E | bank 07 (asm.py has no reach for 07; ≈150) | yes |
| .b title setup | 02:AA88, AAD9, AB78, ABDE, ABCE; AE49, AE3D, AE01, B033 | 86+46+65+29+7 | yes |
| .c title exit | 02:AC43, ACA9; ADA5 | 77+15 | yes |
| .d title → menus | 02:ACBD; ACF8, AE9B, AA20, AA2F | 267 | yes |
| .e attract demo (deferred) | 02:ABFE; 07:C4DB gate | 37 + gate | no (idle only) |
| .f/.g menu 1 | 05:8338; 8355, 8593, 860C, 863A, 8673, 868F, B913, B9AF, B9BD | 410 | yes |
| .h/.i menu 2 | 05:871A; 8731, 87DC, 882F, 884F, 8868, 8885, 88D0, 88FF, 8AA8, 8AB7 | 287 | yes |
| .j menu 3 | 05:8DBC; 8DD0, 8E3C, 8EE5, 8EFF, 8F73, 8F79, 8FCF, BE9F, BEFA, 801E | 227 | yes |
| .k menu 5 | 05:8ABE; 8AD5, 8C73, 8CC6, 8CEE, 8D0A, 8DBB | 252 | no |
| .l/.m menu 6 | 05:9357; 9396, 94C2, 955D, 95E6, 96AA | 313 | no |
| .n menu E | 05:B2B2; B3DE | 180 | yes |
| .o integration | ClassicMatchStep screen 1 → title dispatcher; 05:8055 subs 0, C and the new handlers | small | yes |

Dependency graph: a → {b, f, h, j, k, l, n}; b → c → d → (e, deferred); f → g; h → i; l → m;
{b, c, d, g, i, j, k, m, n} → o → E3.3.e.2 (profile acceptance).
Already ported and reused: sound driver (bank 00), OAM builder (bank 04), match objects (bank 06), start defaults
05:86B3, reset 05:B3D8/BB47, environment B9C4, transition 929B/BB84, menu tail 90A9, half-time menus, fixed-bank
helpers (fades D047/D062/D073, EC8F, EE35, …).

## Confirmed / hypotheses
- Confirmed (dynamic, pinned emulator): the default route's screen sequence above; the dispatch tables (static).
- Hypothesis: the semantic role of each menu (mode, team, opponent, …) is not established here; the leaves port the
  routines literally, so the role does not affect correctness.
- Coverage is what five input runs reached, not a proof of all paths: each port leaf asserts all branches of its
  routines statically through its ROM differential test, which covers unreached paths too.

## Verification
`python scripts/tasks.py --check`: see the commit. No code in this task.
