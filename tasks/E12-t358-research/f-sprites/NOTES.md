# E12.f notes

## Files
- `tests/Nes.Oracle/T358/T358Machine.cs`: planar OAM and uploaded sprite tiles (`PlanarSprites`), the mapper nibble latched per bank
  register (`LatchedOuter`), `$401B` colours (`Colours`), `FrameRaw` (8-bit palette values), `Oam`, `Palette`, `ExtraPpu`, `OnStep`,
  `WatchFrom/WatchTo`. Both switches are off by default (earlier findings were made without them).
- `tests/Nes.Oracle/T358/T358SpriteData.cs`: static model (records, tile banks, colours, supers, chains, scripts).
- `tests/Nes.Oracle/T358/T358Menus.cs`: menus into a match (E12.b schedule), optional team ids on 02/86.
- `tests/Nes.Oracle.Tests/T358SpriteTests.cs`: model against the machine.
- `research/T358Sprites/` (console tool: `extract`, `verify`, `probe`), `research/tools/t358_dis.py` (extended 6502 disassembler).
- `research/notes/T358-SPRITES.md`: findings.

## Output (local, not committed): `artifacts/t358/sprites/`
- `teams/NN_<team>.png`: blocks of the six characters (outfield bodies) and the goalkeeper bodies of character 5; 148 frames each,
  cells 70 x 58 with the frame id above; home kit (shirt 0, shorts 0). `.json`: per character name, super, palette (16 RGB), cells
  with anchor (object position). `.slots.png`: grey = palette slot x 16 (+8 for fixed-row pixels), for recolouring.
- `supers/super_XX_<owner>.png/.json`: ball frames of the super and its chain in order of first use (super $1E: second row = the
  alternate frames); JSON with phases, scripts (steps x frame), owners.
- `kits.png/.json`: 16 shirts and 16 shorts.

## Confirmed / hypotheses
See `research/notes/T358-SPRITES.md`.

## Tests
- `dotnet test tests/Nes.Oracle.Tests --filter FullyQualifiedName~T358`: 7 passed (4 CPU, boot, 2 sprite cases), 30 s.
- `T358Sprites verify` x 3 (8000 frames each): 4757 objects equal, 0 differ.

## Side effects outside the repository
The emulator copy run for reference snapshots (scratchpad) used `C:\Users\Enot\.mednafen` as its home (created 2026-12-02 19:53,
snapshots, a cfg, a save). It is not used by the developer's emulator (that one keeps its files in its own folder); removal was
left to the developer.

## Handoff
- Name the player frame ids (states) from Core movement codes, if the client needs names.
- Extract types 5-9 (victory, flags, vehicle, logo) when a screen needs them.
