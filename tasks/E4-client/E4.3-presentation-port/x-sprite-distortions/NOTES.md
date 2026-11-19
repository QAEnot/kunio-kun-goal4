# E4.3.x notes

## Files
- `src/Game.Presentation/ClassicPresentation.cs` — `Leaf(0xEE9A)` marks the sprite CHR banks; the next callback with
  RAM writes R2..R5 := `$05B8..$05BB` to the bus (`SpriteBankUpdates`).
- `tests/Game.Presentation.Tests/ClassicPresentationTests.cs` — asserts the updates happen and that R2..R5 equal
  `$05B8..$05BB` after 3000 steps (3 seeds).

## Confirmed
- Static: sprite CHR banks R2..R5 are written only by 07:EE9A; callers 07:CFB2 (field setup CF93), E924 and E93D
  (screen loader E8E6, drawn by the E4.3.u port). Core reports CFB2 as a leaf without RAM; between CFB2 and the next
  RAM callback (E3D9) CF93 writes only `$05AC/$05AD/$05BC/$05BD`, so applying the banks there is exact for the picture.
  `$4E` (Core's shadow) is not touched; `$8000` is set back to `$4E`.
- Visual: video `artifacts/video/prototype-sprites-fixed.avi` (25 s, 501 steps, 20.0/s, 0 dropped). Frames at 3 s and
  12 s show whole players (heads, bodies, team colours); before the fix the same scenes had players built from wrong
  tiles.

## Not done (left in the card's scope as follow-ups, not needed for the fix)
- Other main-code CHR/mirroring writes not reported by Core: none found for sprites (EE9A has three callers); a full
  `STA $8001`/`$A000` sweep and a pixel comparison against a Mesen RAM+PPU capture remain open.
- Original effects (flicker 03:BF23, 8 sprites per line) are kept; documenting them with examples is left for E7.g.

## Tests
`ClassicPresentationTests`: 2/2 passed (≈40 s).
