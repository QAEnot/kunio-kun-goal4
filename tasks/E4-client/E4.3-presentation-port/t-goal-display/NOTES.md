# E4.3.t notes

## Files
- `src/Game.Presentation/Port/ClassicGoalDisplay.cs`: `Run(ram, rom, bus)` = 07:F166..F33F.
- `tests/Game.Presentation.Tests/Port/GoalDisplayTests.cs`.

## Confirmed findings (ROM differential test)
- Branch on the goal flag `$05F5` (F166-F17D): `& $7F` ≥ 2 and positive → F2AC; ≥ 2 and negative → F2EA;
  `$80/$81` → F182; `0/1` → F1E6. Every branch sets PPUCTRL increment 32 (`$4C |= 4`, `$2000`) and ends at F33A
  (`$05F5 := $FF`).
- F182 / F1E6: pointer from 07:F248 / 07:F24C indexed by (flag & 1)·2 / flag·2 into `$0C/$0D` (RAM writes kept);
  then 6 bytes to `$228B`/`$2294`, 11 to `$220C`/`$2213`, 6 to `$21CD`/`$21D2`, all through `($0C),Y` with Y
  running on (23 bytes per piece table: 07:F250, F267, F27E, F295).
- F2AC: 07:F328[0..3] to `$21D1`, [4..8] to `$21D2`. F2EA: 07:F331[0..3] to `$21CE`, [4..8] to `$21CD`.
- Only fixed tables are read, no data-dependent loop: no hanging input.

## Verification
- `GoalDisplayTests.MatchesRom`: 3060 ROM calls (every `$05F5` value 0..$FE, extra 0/1/$80/$81), PPU writes and all
  RAM equal; paths F182 #0/#1, F1E6 #0/#1, F2AC, F2EA.
- Whole Presentation project: 55 passed.

## Hypotheses
- What the four pieces and two strips show (goal net / score marks) is not checked visually; E4.3.n/E4.4 frames will.

## Handoff
- E4.3.w (dispatcher F0B4): call `ClassicGoalDisplay.Run` when `$05AB` bit 7 is clear and `$05F5` ≠ `$FF`.
