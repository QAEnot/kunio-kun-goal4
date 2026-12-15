# E27.d notes

## Files
- `src/Game.Core/Shots/ShotPreview.cs`: `SuperLink` and `ShotPreview.Link(rom, rule, id)` (next, subtype, the subtype's scale,
  vertical speed and timer; T358's table for the hack rule). Scope widened to `src/Game.Core/Shots/` for this (the T358 links are Core's).
- `src/Game.Content/Teams/SuperSheet.cs` (new): `Looks`, `Phases`, `Png` (indexed sheet of the ball's looks), `Json`; `BallLook`
  delegate (Content does not reference Presentation; the editor passes `BallSprite`). `TeamArtSheet.DrawHex` internal for the labels.
- `godot/Scripts/TeamEditor/SupersView.cs`: "Экспорт…" (PNG + JSON beside it, the kicker's power when the kicker owns the super);
  `Export(path)`, `Message`; `TeamEditorView` shows its messages in the status line.
- `godot/Scripts/Boot/RomPicker.cs`: TEAM EDITOR smoke exports Brazil's super and checks the JSON path length.
- `data/text/*.json`: `editor.supers.export*`; `docs/CONTENT_PACKS.md` §3.6 "Export of a super".

## Seen
- Brazil $1D: 5 looks (the bird ball $20/$21, the low bird $1E/$1F, the ordinary ball $00), 27 x 27 cells, PNG 1.3 KB, JSON 11 KB.
- Cameroon $19: big ball $40, flash $41, then $45 (blank tile: the ball vanishes after the flash), then the ordinary ball. This makes the
  E27.c hypothesis (empty $45 is the original's look, an invisible-ball super) likely; still to confirm in Mesen.

## Tests
- `Game.Content.Tests` `SuperSheet` 2/2: every super of both rules exports (sheet size, each look at its cell's point, JSON super/power,
  path = Core's path, phases from frame 0 to the last, phase links are chain links or $00).
- `Game.Core.Tests` `ShotPreview` 6/6 (new: `Link` follows the chain the preview runs, T358's $08 → $2E).
