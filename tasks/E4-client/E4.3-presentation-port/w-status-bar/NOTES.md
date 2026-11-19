# E4.3.w notes

## Files
- `src/Game.Presentation/Port/ClassicStatusBar.cs`: `Frame0(ram, rom, bus)` = 07:F0B4..F0CD (calls
  `ClassicFieldColumns.Run`, `ClassicGoalDisplay.Run`, `StatusBar`), `StatusBar(ram, rom, bus)` = 07:E170..E212.
- `tests/Game.Presentation.Tests/Port/StatusBarTests.cs`.

## Confirmed findings (ROM differential tests)
- F0B4: `$05AB` bit 7 → F0CE; else `$05F5` ≠ `$FF` → F166; else `$05F8` negative → E170; else nothing.
- E170: `$05F8` ≥ 0 → nothing. Otherwise `$4C &= $FB`, `$2000`. First call (`$05F9` = 0): `$2BF0..$2BF7` := `$AA`
  (attribute row of the bar), `$05F9`++, and nothing else (E1F8-E212). Later calls: pointer 07:E219[kind·2] into
  `$0C/$0D`; rows of 21, 20, 21 bytes (Y 0..$14, $15..$28, $29..$3D) at `$2B06`, `$2B26`, `$2B46`; `$05F8 &= $7F`;
  kinds 1 and 2 also clear `$05FA` and `$05F7` (scroll delay of the message).
- Seven messages (kinds 0..6, table 07:E219); Core writes only these (with bit 7).
- Kinds 7..$7F read pointers past the table: 61 of them match the ROM in the port; 60 point at memory the port
  does not model (PPU/APU/stack page) and throw `NotSupportedException`, exactly where the oracle reports an
  unknown read.

## Verification
- `StatusBarMatchesRom`: 2800 ROM calls, 9 paths (not requested, attribute row, messages 0..6).
- `Frame0MatchesRom`: 2400 ROM calls, outcomes columns / goal / status bar / none.
- `KindsPastTheTableMatchRomOrThrow`: 121 kinds, 61 match, 60 throw.
- Whole Presentation project: see commit.

## Hypotheses
- None.

## Handoff
- E4.3.p (dispatcher 07:EFAD): frame `$51 = 0` → `ClassicStatusBar.Frame0`; `1` → `ClassicVramUpload.Frame1Hud`;
  `≥ 2` → `ClassicVramUpload.Frame2`.
