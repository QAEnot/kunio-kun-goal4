# E22.c: notes

## What the client does now
- Stadium screens (00/05 goal, 00/08 half time, 00/0A victory, 00/0C tie) are drawn the way T358 draws them. The pack's new file
  `graphics/t358-stadium.bin` (kind `stadium-image`, docs/CONTENT_PACKS.md §3.18) supplies the tiles and colours. The original's name
  tables, attributes, scroll and fades stay as they are.
- After a goal (sub-screen 3, `$5C` bit 1), the HUD lines show T358's black band with "GOAL!" and its white shine. In 16:9 and Fill the
  band replaces the new HUD panel; in 4:3 it covers the status bar lines.
- Stadium screens fill the 16:9 / Fill canvas instead of showing bars:
  - Left and right, the name tables wrap (crowd, TECHNOS band, grass).
  - Above the frame the crowd repeats; below it, the last row of grass repeats.
  - The console frame with its sprites stays in the middle.
  - The client no longer paints these screens' bars (E22.a's `FillPillarbox`); the backdrop takes the edge colour.
- Without the pack file, the original's pictures are drawn as before (still wide, with no bars).

## Files
- `src/Game.Content/Packs/T358Stadium.cs`: builds the file from the T358 ROM (SHA-256 checked) and parses it. The file holds 4×16 NES
  colours and two 256-tile tables of colour numbers: CHR $A000 (stadium) and $0000 (HUD, the band).
- `ContentPack`, `PackManifest`, `ClassicPackBuilder`: the `stadium-image` kind, last in the presentation hash.
- `src/Game.Presentation/Modern/StadiumArt.cs`:
  - `IsStadium` and `IsGoal`;
  - the ground tile swap (`Tile`);
  - the fade (`Dim`, from the original's palette entry 1);
  - `Sample` / `RenderWide` (wide background, also without the art);
  - `RenderBand`.
- `Ppu/ScanlineRenderer.cs`: `Skin`. Background pixels come from the art's tiles and colours. The left 8 px are not hidden, because T358
  does not hide them.
- `ClassicPresentation`: `Stadium`, `StadiumRendered`, `StadiumScrollX/Y`, `GoalBandFrame`.
- `Modern/ModernView.cs`: the wide stadium (Wide and Fill), the band over the HUD panel (all three formats), and `FillContent` for the
  stadium.
- Client: `KunioSession.Stadium`, `PpuFrameSource.UseStadium` / `TakenStadium`, `MatchRunner`, `NetMatchRunner` (no bar painting on a
  stadium frame). The flow screenshot `flow-match-0003-goal.png` was added.
- Tests:
  - `Game.Presentation.Tests/T358StadiumTests.cs` (new).
  - `Game.Content.Tests/T358StadiumFileTests.cs` (new).
  - `FillCanvasTests` and `ModernViewTests`: the stadium frame now fills the canvas.
- `tests/Nes.Oracle/T358/T358Machine.cs`: `Vram`, `NameTableIndex`, `BackgroundChrOffset`, `Scroll`.
- `tests/Nes.Oracle.Tests/T358StadiumProbe.cs`: an env-gated probe (`KUNIO_T358_STADIUM`). It dumps VRAM, palette, RGB, frames and a
  log of sub-screen 3.
- `research/notes/T358-MATCH.md`, `docs/CONTENT_PACKS.md` §3.18.

## Confirmed (T358Machine against the presentation)
- Name tables and attributes of 00/08 are the original's, cell for cell, except:
  - the ground rows 24-29: T358 writes $10, $20, $02, $02, $20, $20 where the original has $11, $21 ×5;
  - the score;
  - the crowd (see below).
- Background tile n is the 32-byte tile at T358 CHR $A000 + n×32. The banks are the same on 00/05 and 00/08.
- The palette RGB values written through $401B are exactly NES colours:

  | Row | Colours |
  |---|---|
  | Band | $21 / $12 |
  | Ground | $2A / $1A |
  | Scoreboard | $00 / $27 |
  | Crowd | $2B / $26 |

  Every row also has white $30 and black $0F.
- The "GOAL!" band:
  - HUD name table rows 24-26 from HUD CHR $0000. Screen line 184 shows HUD pixel line 187.
  - Letters appear in frame 11 of sub-screen 3.
  - The shine runs over the attribute groups ($FF = palette row 3, white): groups 1-7 once from frame 16, then groups 1-6 every
    24 frames from frame 43, 3 frames per group.
  - From frame 196 the hack fades its RGB to black.
  - Screen lines 237-239 are overscan garbage: attribute bytes shown as tiles.
- In the original, sub-screen 3 after a goal has `$5C` = $42; at the end of a half it is $40.
- Tests:
  - `HalfTimeStadiumIsTheHacks`: 720 cells pixel for pixel equal to T358's at frame 100 of 00/08. The other 240 cells are all crowd on
    both sides.
  - `GoalBandIsTheHacks`: 188 frames (8-195) of HUD lines 184-236 equal to T358's.

## Hypotheses / open
- Crowd: in the same state, T358 wrote $E1-$F8 in all three of its runs. One presentation run wrote $60-$63 / $70-$73, and 00/05 in the
  client shows a darker crowd: other ids, drawn with T358's tiles of the same ids. Two explanations remain open: the original picks the
  crowd from state that T358 changes, or the runs simply differ. Not traced.
- The band ends with sub-screen 3 instead of fading like the hack's (its RGB fade has no NES steps).
- Step 4 (figures in T358's sprites on the stadium screens) is not done. The running or celebrating player is still the original's sprite
  (console OAM). Hand it to E22.d with the victory scene.
- Only 00/05 and 00/08 were checked in T358 (00/0A and 00/0C share the code and tiles; E22.b captures).

## Screenshots (git-ignored, `artifacts/t358/dev/e22c/`)
- Client 16:9 with the new pack: `client/flow-match-0003-goal.png` (band), `client/flow-match-0005.png`, `client/flow-match-0008.png`,
  `client/flow-match-000A-*.png`.
  - Compare with `../e22b/t358-0331.png` (band), `t358-1166.png` (00/05) and `t358-0229.png` (00/08).
- T358Machine: `half/` (00/08), `att80/` (goal: 00/03 band, 00/05); `cmp/ours-0008.png` against `cmp/hack-0008.png`.

## Tests
- `Game.Presentation.Tests` T358Stadium 2/2 (about 65 s, private ROMs).
- `Game.Presentation.Tests` "Fill|ModernView|WideView|ScanlineRenderer|MatchOver" 42/42.
- `Game.Content.Tests` "ClassicPackBuilder|ContentPack|T358|Font" 59/59, T358StadiumFile 2/2.
- Client flow smoke with the new pack: ok (16:9 shots above).

## Handoff
- The developer's local pack `artifacts/packs/classic` must be rebuilt with `--t358` (done after the merge, the old one backed up).
- E22.d: the victory scene 00/0A already gets the stadium. What is left there is the figures (T358's sprites) and the winner's jump.
