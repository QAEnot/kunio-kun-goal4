# E8.g notes

## Cause (confirmed)
- The client's PpuFrameSource steps a match through the presentation (ClassicMatchStep.Run), which, unlike ClassicMatch.Step, went on
  after a match with rules was over (02/01, the original's main menu). MatchRunner checked MatchRules.IsOver once a host frame, after
  several steps (the flow smoke runs 4 console frames a Godot frame): when the match ended inside a host frame, the next step ran the
  original's menus with the pads. From there either a new match of the original's started (its half-time break was held: the locker
  room "before half 2" again and again, the match never over), or the menu 02/05 was set up, whose text 05:8D69[4] (05:8DA9, 19 bytes)
  the pack lacked the last byte of: "Classic PRG byte 0x14DBB is not in the content pack" (stack: ClassicHalfTimeMenu > ClassicMenuScreen5).
- Seen with Minibattle, no overtime, no penalties (a draw goes 0B > 0C > 02/01 in two steps), but any end can be stepped past.

## Fixes
- `ClassicMatchStep.Run`: with rules, a step at MatchRules.IsOver does nothing (as ClassicMatch.Step).
- `MatchRunner`: the end is checked before every step, not once a host frame.
- `data/rom-ranges.json`: 05:8D61 range 90 -> 91 bytes (the text's last byte; the original game's menu 02/05 reads it). The generator
  `research/tools/rom_inventory.py` would drop it again: its listing table ends one byte early there (not fixed).
- `ClassicPrgRom.HasPrg` / `HasChrByte` (for the probe).
- Diagnostics: the locker room logs whether it resumes a held match; the flow smoke fails at the 9th locker room (a loop) instead of
  waiting for its timeout.

## Tools
- `tests/Game.Presentation.Tests/SparseRomProbe.cs` (skipped without `KUNIO_SPARSE_PROBE=<pack dir>`; `KUNIO_SPARSE_N`, `KUNIO_SPARSE_STEPS`,
  `KUNIO_SPARSE_AFTER_VERSUS`): parallel matches through the presentation with random pads, settings, locker-room edits and tunes; every
  ROM read recorded on the full ROM and looked up in the pack. 32 matches in about 4 minutes; before the fix it found nothing (the menus
  are reached only by the client's extra steps).
- Parallel Godot flow runs (three at once, the client built once).

## Tests
- `MatchOverTests` (fails without the Core guard, passes with it).
- Game.Content pack/range tests 16/16; Game.Core Sparse/Inventory/Flow 99 passed, 2 skipped.
- Flow runs Korea vs Senegal: see the report.
