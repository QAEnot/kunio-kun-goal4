# E16.b notes

## Files
- `src/Game.Content/Packs/IndexedPng.cs`: indexed PNG reader (depth 1/2/4/8, filters 0-4, no interlace) and an encoder for tests and
  tools.
- `src/Game.Content/Packs/SpriteSheetFile.cs`: `SpriteSheet` (cells → CHR tiles, indices 0-15, own colours = PLTE 9-15).
- `PackManifest` (kind `sprite-sheet`, file field `chrTile`, `PackFileEntry.ChrTile`), `ContentPack` (`SpriteSheetFiles`,
  `ResolvedContent.SpriteSheets`, presentation hash `sprite-sheet <chrTile> <length>`).
- `src/Game.Presentation/Ppu/PpuState.cs`: `ChrOffset` (MMC3 mapping; `ReadChr` uses it).
- `src/Game.Presentation/Modern/SpriteSheets.cs`: tiles with art, own colours.
- `SpritePalettes`: with sheets the rows hold slot 1-8 = roles, 9-15 own colours; `SheetColour`; updated every frame.
- `SpriteLayer`: `Sheets`; `Render` draws a player's part from the sheet when its CHR tile has art (not while T358 draws).
- `ClassicPresentation`: palettes resolved right before the sprites are drawn (the frame's palette), sheets passed.
- Godot: `PpuFrameSource.UseSheets`; `MatchRunner` applies `KunioSession.Content.SpriteSheets`.
- `docs/CONTENT_PACKS.md` §3.15, kind table, §6 order.
- Tests: `tests/Game.Presentation.Tests/SpriteSheetTests.cs`, `tests/Game.Content.Tests/SpriteSheetFileTests.cs`,
  `ContentPackTests.SpriteSheetsReachTheSetAndNeedAChrTile`.

## Confirmed
- Some keeper parts name a sprite palette in their metasprite attributes other than the object's (04:83BC): found by the sheet test
  (object 11, step 3: CHR $06 against the kit row). E16.a gave such parts the kit too; now only parts in the object's own palette
  get a kit owner (E16.a's frames and counts unchanged).
- Resolving the kit colours inside far $01 lagged the frame's palette by one frame during fades (the NMI uploads after it); they are
  now resolved when the field view is drawn. This also moves E16.c's T358 kit slots 3-6 to the frame's palette.

## Decisions (developer, 2026-12-03)
- T358 players win over sheets; sheets replace players (objects 0-11) only.
- Format: indexed PNG + `chrTile`; 0 transparent, 1-8 kit roles, 9-15 own colours from PLTE. Default role colours as in §3.15
  (hair = outline colour, socks = shirt colour: this project's choice).

## Hypotheses / open
- Own colours 9-15 are one set for all sheets (the last sheet's); per-sheet colours would need more indices.
- With T358 on, there are no free colour indices for sheets (rows are T358's); "sheets win" would need per-frame index allocation.
- No real art yet; the client path is only smoke-tested without sheets in the pack.

## Tests
- `SpriteSheetTests`: 4 passed. A sheet of all 8 192 CHR tiles redrawn with the roles of the original colours gives the same RGB
  picture as CHR + default kits (Wide and Classic, 800 steps, 2 333 field frames, 937 617 pixels from the sheet); a 15-index sheet
  draws every index 1-15, object 0's row = kit roles + PLTE 9-15 (1 545 frames).
- `KitTests` still 4 passed (same counts as E16.a).
- `Game.Presentation.Tests` filtered (Sprite, Modern, T358, Kit, Wide, Hud, Ppu): 108 passed.
- `Game.Content.Tests` filtered (SpriteSheet, ContentPack, Kit, Manifest, PackBuilder, T358): 51 passed (PNG depths 1/2/4/8, filters
  0-4, cells, PLTE colours, errors, pack load and hash).
- `Test-GodotClient.ps1 -Flow`: OK.

## Handoff
- Content: draw real player art (a later task); E7.f/g can export CHR tiles as an indexed PNG template with `IndexedPng.Encode`.
