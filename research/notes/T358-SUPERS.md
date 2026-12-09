# T358 super shots against the original (E23.a, 2026-12-09)

Original: 04:BA1B..BE0B (`src/Game.Core/ClassicShot.cs`). T358: the same code at 08/09 `$BA1B..$BE0B` (8 KiB banks 08/09 = the
original's 16 KiB bank 04), RAM moved as in T358-PASSES.md (X `$78A0/$78C0`, Y `$7900/$7920`, Z `$7960/$7980`).
Disassembler: `python research/tools/t358_dis.py "research/roms/Goal 3 NST [T358].nes" 08,09,FE,FF BA1B 80`.

## Confirmed on the machine
Probe `tests/Nes.Oracle.Tests/T358SuperProbe.cs` (skipped by default; T358Menus.ToMatch, scripted pads, hook at `$BA1B`/`$BAD3`
with bank 09 at `$A000`). The model below predicted `$050F` for **189 of 189** chooser calls (31 + 158 in two matches; 10 of them
the original would choose differently).

**Chooser** (`$BA1B`):
1. Facing: the owner's `$04A3` (or the forced one, below); X mirrored as `$0400 - X - 1` when facing left (as the original).
2. Zone from `$BB0E` (lo, hi pairs): **$01FF, $0290, $0390** (original $0160, $0290, $0350); `$1C` = 0, 2, 4, 6.
3. No-super window (below): `$1C` = 0. Then Z high byte non-zero: no super (as the original).
4. Height thresholds by `$57 & 3` (+3 for a CPU owner, `$0650` bit 7): high (owner movement $33/$37) `$BDD7` =
   **10 1C 20 24 1C 14** (original 10 1C **24** 24 1C 14), low `$BDDD` = 20 32 38 38 32 2C (unchanged).
5. `$BB16[$1C (+1 high)]` = 00 00 02 FF 01 FF 00 00 (unchanged). $FF: **per character**: Y = `$052C[owner & 1]` x 6 +
   `$0532[owner]`, power `$BE20,Y` added (saturating), super `$BEF0,Y`. Values equal the original's per-team supers and powers
   (14 teams; ids 14-15 are $FF).
6. Power adds as the original (`$04E4`, +$28, `$BD0F` for supers 0-2). Super $02 also writes `$0777` = 2 (below).

**Chains** (`$8400 + 2s`: next, subtype; physics `$8500 + 2·sub`: scale, vz; timer `$8580 + sub`), forced supers on the
machine: `$08 -> $2E` (sub 05 -> 04), `$09 -> $11 -> $2F -> $30` (06, 07, 07/01, 03), `$0F -> $12 -> $2C` (02, 01, 01/03),
`$23` ends. `$FF` as next (entries $2C, $30) waits like any bit-7 entry and the shot ends before $7F is reached: a terminal
"hold". The subtype is re-applied at every link (the handler reruns aim and physics while `$050F` < $80), as in the original.
Physics rows 00-09 and timers equal the original's. Unreachable: $2D, $31 (subtype $FF), $32 (subtype $0A: 07 00 7F), $33.

Everything else on the shot path is byte-equal to the original apart from the RAM moves; at the chain's end the hack keeps the
old power in register Z (`$BD1A`) and stores 0 like the original.

## From the code only (not seen on the machine)
- **No-super window** (12:`$8EA0`, called every frame from the list at 12:`$8022` while `$5C` = 0): when the ball's movement is
  `$91` (held by its owner, 06:8E21) and the owner's `$0486` is $D0 or $D8 (in the air, holding the ball): `$0725` = $0C,
  `$0726` = owner. Each frame `$0725` counts down; while it is >= $0A (2 frames) and the owner is still `$0726`, the hack sets the
  owner's `$0486` = $D8 and `$052A[side]` = $80 | (bit 0); a change of owner in those frames clears the window. The chooser
  (`$7160`/`$7167`): `$0725` != 0 and owner = `$0726` -> clear `$0725`, zone 0. Meaning: **a ball caught in the air cannot be
  shot as a super for about 12 frames**. 30 000 + 190 000 probe frames never set it (no aerial catch by the scripted pads).
- **Forced facing** (`$0776`): 06:AD86 (the original's STY `$04D6` before ball movement 5, the one-touch shot) now calls `$6730`:
  owner := Y and, when the owner's movement is $5B (the skill jump of 06:A03F bit 6, which already faces the team's way at its
  start), `$0776` = 1. The chooser (`$6750`) then takes facing `$6777[side]` = $00/$80 (side 0 when `$57` is $22 or $62) once
  and clears `$0776`. Meaning: the one-touch skill shot goes towards the team's attack whatever the facing became in the air.
- **`$0777`**: = 2 when the chooser picks super $02; 12:`$8A20` counts it down while no super runs; 12:`$8A30` sets 4 and
  `$0778` = power (called after `$05CA` != 0, from 0A:`$A9CB`); `$6299`: >= 4 -> 0, `$5C` = $48, sound $2D. On the machine it was
  set to 2 and stayed (no countdown, no >= 4 in 30 000 frames). Effect on play: none observed. Open.
- **Reset** (`$6439`, replaces the STA `$0510` at `$BA2C`): also clears `$0784`, `$078B`, `$078F` (`$078F` is the held-pass shot's
  flight, T358-PASSES.md; `$0784`/`$078B` not read here).

## Animation
T358 draws shots with its own interpreter (1C:`$8000`); scripts by `$050F & $7F` from 1C:`$8300` (big-endian pointers into
1C/1D, 96 bytes apart from $04 on). The records start with $FF for most supers; their format is not decoded. The remake's ball
frames for the new numbers $2C, $2E, $2F, $30 must come from there (pack data) or from the original's script of the same subtype.

## Open
- The aerial catch window and the forced facing seen on the machine (need a scenario: a high pass caught in the air, a $5B jump).
- `$0777`/`$0778` and the `$05CA` path; `$0784`/`$078B`.
- The shot script records (1C:`$8300`).
