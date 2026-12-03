# E14.q notes

## Files
- `src/Game.Core/Sprites/T358SpriteImage.cs`: `OptionalPrgBanks` ($28), `EmblemSize`, `Emblem(team, rgb)`; `Build` adds bank $28 and the
  emblems' CHR units; `Parse` still takes images without them.
- `godot/Scripts/Ui/VersusArt.cs`: draws the emblems over the original's boxes and the team names (language, capitals) under them, dimmed
  with the fades. `MatchRunner` uses it on the versus screen; `RomPicker`'s smoke draws it into `e14m-versus.png` and prints
  `KUNIO SMOKE VERSUS art ...`.
- `tests/Nes.Oracle.Tests/T358SpriteImageTests.cs`: `EmblemsMatchThePresentationScreen` (all 14 teams against the hack's frame).
- `research/T358Sprites/Versus.cs` (`versus` command); `research/notes/T358-SPRITES.md` section "Presentation screen 02/83".
- `docs/CONTENT_PACKS.md`: bank $28 in the sprite image.

## Confirmed
- See the note: records, tiles, colours; 0 differing pixels for all 14 emblems.

## Hypotheses / open
- The hack's flags, header and VS logo are not taken (the flags were right in the original, developer 2026-12-02).
- "Played as Japan 2" (Context) was the player sprites: fixed in E16.c.

## Tests
- `T358SpriteImageTests` 5/5 (1 min); Game.Content T358/ContentPack/PackBuilder 21/21.
- Godot smoke with a pack rebuilt by `--t358` (`artifacts/packs/classic-e14q`): all ok, `VERSUS art T358 emblems`; flow smoke with
  Korea vs Senegal: ok (one earlier run stopped on "Classic PRG byte 0x14D (sparse ROM)": not from this task, see the report).

## Handoff
- The local pack must be rebuilt with `--t358` to show the emblems.
