# E11.c notes: sprites of every object, every frame

## Files
- `src/Game.Presentation/Modern/SpriteLayer.cs` (new):
  - `SpritePart` (16-bit X relative to the camera copy $F0, OAM Y, tile, attributes);
  - `Emit(ram, rom, list, classic, parts)`: the per-part logic of 04:8031 without its RAM effects. `classic: true`
    reproduces OAM (8-bit X, wrap drop at the 0/255 edge, 64 limit); `false` keeps 16-bit X and drops nothing;
  - `SaveList` (at far $11, before the 03:BF23 flicker), `Build` (at far $01), `Render` (PPU priority rules, no
    8-per-line limit).
- `src/Game.Presentation/ClassicPresentation.cs`: `Sprites`, `ViewPixels` (the field view + weather OAM 0-11 + all
  parts). The offset is `$EC − view left`, so the classic relation of sprite X ($F0) to the scroll ($EC) stays.
- `tests/Game.Presentation.Tests/Modern/SpriteLayerTests.cs` (new, 3 tests).

Deviation from the card: `Port/ClassicSpriteOam` stays the literal port, because its RAM effects (scratch, $05E3,
$F4) are compared with the ROM. The new emitter is a second implementation of 04:8031. Its classic mode is
checked equal to the port's OAM on every step, so both stay pinned to the ROM.

## Confirmed findings
- 04:8031 fills OAM from slot 63 down, the list from its end (the back object first), so the front object gets
  the lowest slot (the highest priority). The modern parts keep this order.
- At far $01 time the list is post-flicker. Saving it at far $11 gives the stable depth order of 04:B204.
- The 81B4 marker arrows (entries ≥ $0E after OAM overflow) exist only because of the 64 limit. The modern path
  draws markers as normal objects.

## Tests
- `dotnet test Kunio.sln -c Release`: Presentation 145 (+3), Core 519, Oracle 82, Content 39, Audio 51; 0 failed.
- `RenderEqualsThePpuSpritePass`: 40 random OAM/CHR/palette/background cases (8×8 and 8×16): pixel-equal to
  `SpriteRenderer` with the limit off.
- `ClassicEmissionEqualsOamAndModernDropsNothing`, 2 seeds × 3000 steps:
  - the classic emission equals OAM in 3042 steps;
  - 61 steps at the 64 limit;
  - up to 75 modern parts;
  - never fewer modern parts than classic;
  - in 14 303 frames whose OAM order equals the modern order, the view equals the PPU frame in 589 379 963 pixels
    (the E11.b background artefacts excluded).
- `WideViewDrawsObjectsInTheMargins` (Wide, 3000 steps): 8226 frames, 3843 parts outside the original window,
  552 941 sprite pixels drawn in the margins.

## Hypotheses / open
- Weather sprites (OAM 0-11) are still drawn in the 256 px screen space: E11.h.
- When a step has several NMIs, the frames before far $01 use the previous step's parts (as OAM does on the console).

## Handoff
E11.h (wide weather), then E11.d composes `ViewPixels` and the HUD into the 416 × 234 canvas.
