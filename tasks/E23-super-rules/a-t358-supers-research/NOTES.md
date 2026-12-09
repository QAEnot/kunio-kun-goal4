# E23.a notes

## Files
- `research/notes/T358-SUPERS.md` (new): the T358 super shots against the original, confirmed vs code-only.
- `research/notes/T358-SPRITES.md`: "Super shots" shortened to a link (animation line kept).
- `research/RESEARCH_LOG.md`: entry 2026-12-09.
- `tests/Nes.Oracle.Tests/T358SuperProbe.cs` (new, skipped by default): the machine probe (chooser log, forced supers, RAM flags).

## Confirmed (machine)
- Chooser model = machine for 189/189 calls (10 differ from the original's choice): zones $1FF/$290/$390, high threshold 32 at
  index 2, per-character table `$BE20/$BEF0` (values = the original's per team).
- Chains with forced supers: $08 -> $2E; $09 -> $11 -> $2F -> $30; $0F -> $12 -> $2C; $FF next = terminal hold; subtype
  re-applied at each link. $2D, $31-$33 and subtype $0A unreachable.

## Hypotheses (code only)
- `$0725` window: ~12 frames without a super after an aerial catch (ball movement $91, owner `$0486` $D0/$D8); the first 2 frames
  also force `$0486` = $D8 and `$052A` bit 7. Never triggered by the scripted pads.
- `$0776`: one-touch shot from the $5B skill jump takes the team's facing.
- `$0777/$0778` (`$5C` = $48 path) and `$0784/$078B`: no effect observed; open.
- Shot animation records 1C:`$8300`: format not decoded.

## Tests
- Probe runs (by hand): default teams 40 000 frames (31 calls, 31 ok); Japan 1 vs Japan 2 150 000 frames (158 calls, 158 ok);
  forced supers 30 000 frames (chains above). Python check: the model in the note.
- `dotnet build tests/Nes.Oracle.Tests` ok (probe compiled and run).

## Handoff (E23.b)
- Port: zones, threshold, per-character table (pack or constants: these are small tables), chain table with $2C-$30 and the
  hold, `$0725` window (state in the snapshot: `$0725`, `$0726`), `$0776` (state: 1 byte). Skip `$0777` until understood.
- New super numbers $2C, $2E, $2F, $30 need ball animation scripts: the original's ClassicShot.Animate indexes 04:BE08 by
  `$050F`; for these use the script of the super they replace ($04, $12, $13 by subtype) unless the T358 records get decoded.
- A Core-vs-machine test can reuse the probe's hooks.
