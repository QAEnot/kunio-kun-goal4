# E16.c notes

## Files
- `src/Game.Core/Sprites/T358SpriteImage.cs`: the sprite image (format "KT358SP1": PRG banks $1A-$1E, $20-$24 and the CHR units
  the players use, 717 KiB), records, tiles (heads per character, shared bodies), pixels, character and stage colours, player
  scripts (table 1C:$8200, bank $1D or $1E from index $46), `FrameAt`, `Tick`, `Facing`.
- `src/Game.Core/Flow/Teams.cs`: `FromEngine` (original team id + roster index -> T358 team and character).
- `src/Game.Content/Packs/T358Sprites.cs`, `PackManifest` (kind `sprite-image`), `ContentPack` (`SpriteImageFile`,
  `ResolvedContent.SpriteImage`, presentation hash), `ClassicPackBuilder` (`graphics/t358-sprites.bin`; creates the folders of
  the files it writes), `docs/CONTENT_PACKS.md` §3.13.
- `src/Game.Presentation/Modern/T358Players.cs`: the hack's frame of each player (the hack's value at the original's step where
  the script has the original's shape, else a shadow interpreter), pieces, colour rows (indices $40-$FF).
- `src/Game.Presentation/Modern/SpriteLayer.cs`: `SpritePart.T358`, `Players`; the players (set 0, objects 0-11) of the modern parts
  come from `T358Players`; `Render` keeps the final colour index per pixel (also for the PPU parts).
- `src/Game.Presentation/ClassicPresentation.cs`: updates the players before the parts are built; renders with them.
- Godot: `KunioSession.SpriteImage`; `PpuFrameSource.UseT358Players`, `DrawsT358Players`, frame colours (`ExtraColours`, `TryTake`);
  `NesPalette.ToRgb` with the extra colours; `MatchRunner` turns it on for matches of the new menus (modern view, pack with the
  image) and saves match frames for the smoke (`KUNIO_MATCH_SHOTS`); `FlowPilot` picks teams (`KUNIO_FLOW_TEAMS`).
- Research: `research/T358Sprites/Map.cs` (`map`), `T358Machine` WRAM range watch; `research/notes/T358-SPRITES.md` "Frame choice".
- Tests: `tests/Nes.Oracle.Tests/T358SpriteImageTests.cs`.

## Confirmed
- Korea looked like Japan because the original's team 1 uses Japan's sprite banks (05:BDF6 `20 14` for teams 0 and 1).
- The hack's player frame follows from the original's state (see the research note): frames 0 of 19 069 differ in two machine runs.

## Decisions
- Kit colours from the original (developer, 2026-12-02): shirt and shorts take colour 2 of the object's original sprite palette
  (the original draws both with it; colour 1 is the outline, 3 the skin), the dark shade one NES row darker.
- Players and goalkeepers only; the ball, shadows and super shots stay the original's (developer, 2026-12-02).
- The classic game (no config) keeps the original's look; the 4:3 and 16:9 modern views of the new menus use T358's players.

## Hypotheses / open
- Scripts of a different shape than the original's run on their own step from the moment the index or direction changes; an
  original script restarted with the same index is not seen as a restart there.
- Slots 12-15 of objects 0, 4, 8 follow the ball frame in the hack ($1F-$22); the stage colours $23-$26 stand in.
- Facing the ball can differ from the hack for a frame when the ball and the player are at almost the same X.
- Fixed colour rows (record attribute low nibble, frames $20-$27 use row 2) are taken as object rows, as the hack's palette RAM is
  laid out; not checked on screen.

## Tests
- `Nes.Oracle.Tests --filter T358`: 11 passed (image vs model: 148 frames, every tile of every character and keeper; frames and
  facing vs the machine; team map).
- `Game.Content.Tests` (ContentPack, PackBuilder, T358, Manifest): 21 passed. `Game.Core.Tests` (Teams, Flow): 91 passed.
  `Game.Presentation.Tests` (Sprite, Modern, Wide): 34 passed.
- `Test-GodotClient.ps1`: OK with the current pack (no image) and with the new one. Flow smoke Korea vs Senegal: frames in
  `artifacts/screens/e16c`.

## Handoff
- The local pack must be rebuilt with `--t358` after the merge (`artifacts/packs/classic`; backup of the old one kept).
- Next: the ball and super shots from T358 (scripts 1C:$8300, bank $1F), the menu sprites (E14.s), kit colours (E16.a/b).
