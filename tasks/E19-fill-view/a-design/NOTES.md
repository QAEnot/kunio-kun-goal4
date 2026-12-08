# E19.a notes: design of the "fill" screen setting

## Files
- `tasks/E19-fill-view/a-design/NOTES.md` (this design).
- New leaves `tasks/E19-fill-view/b-…` to `i-…` (below). No code changed.

## Confirmed findings (code and notes, numbers in field pixels)
- **Field data:** 1024 × 368 (4 pages × 256; 30 + 16 rows), `research/notes/MODERN_VIEW.md` §1.
- **Camera:** `$EC/$ED` X clamped to `$40..$2C0` (64..704) in play, `$EE/$EF` Y to `$00..$AF` (0..175). It is the
  left/top edge of the original 256 × 184 window (§2). Score sub-screens: X 48..464, Y 0.
- **Today's views share one centre**, the original window's centre `(camX + 128, camY + 92)`:
  - Classic: 256 × 184 at `(camX, camY)`;
  - Wide: 416 × 184, `WideView.Left = clamp(camX − 80, 0, 608)`, top `camY`.
- **The visibility rule (far $14, `ClassicSpriteVisibility.Cull`).**
  - Horizontal: Classic uses screen X 8..255; Wide uses inside `WideView`.
  - Vertical, both rules: `(Y − Z) − camY` in 0..255, a 256-line page **below** the camera's top. Lines 184-255
    below the top already count as visible, and nothing above `camY` does.
  - `$F5` adds 16 only when the camera Y high byte is set; in play it is 0.
- **What an object in the drawn area but outside the rule would do (option b),** from the readers of `$D9+o`:
  - `ClassicBallCollision.Overlaps`, 06:B3A0: no contact with the ball unless `$5C & $0C` (both objects must be
    visible);
  - `ClassicAiTeam.FindInWindow`, 03:B034: not a pass or support candidate;
  - `ClassicTerrain.UpdateSurface` (06:A021) and `ClassicBallPass` (06:977B): surface 0, so no mud or puddle effect;
  - `ClassicTerrain.Footprint`, 07:D7FA: no footprints;
  - `ClassicMarkers`, 07:CC4A: the human's marker switches to the overview (CC9C) while the player is drawn.

  So (b) would draw players who cannot touch the ball, get no AI passes and leave no footprints. Rejected.
- **The match config's flags byte is full** (`MatchConfig`, byte 4: bits 0-7 used; bit 6 = Wide). A third rule
  value needs a new byte (config version 2).
- **Snapshot step-state flags:** bit 0 pad-3 freeze, bit 1 Wide, bit 2 half break. Bit 3 is free.

## Developer's answers (2026-12-08)
1. **Compatibility: option (a).** A new rule value `ClassicViewRule.Fill` with one fixed area for every match and
   client. A client whose window is smaller draws a part of it around the camera; a larger window gets the frame.
   `Classic` and `Wide` do not change.
2. **Cap: 640 × 256 field pixels.** 640 is 21:9 at 1080p; 256 is the ROM's vertical visibility page.
3. **Frame past the cap: a decorative frame** (pattern or texture). It needs art; until then a placeholder.
4. **Pixel scale:**
   - integer `k`, the largest with `floor(W / k) ≥ 416` and `floor(H / k) ≥ 234`, so never less than the 16:9
     view;
   - a window smaller than 416 × 234 is fitted fractionally, as 16:9 is today.

## Design

### 1. The rule area R (Core, `ClassicViewRule.Fill`)
- R is 640 × 256, centred on the original window's centre and clamped into the field data:
  - `R.Left = clamp(camX + 128 − 320, 0, 1024 − 640 = 384)`;
  - `R.Top = clamp(camY + 92 − 128, 0, 368 − 256 = 112)`, i.e. `clamp(camY − 36, 0, 112)`.

  Both use the camera copy `$F0..$F3`, as far $14 does.
- **Visibility under Fill:**
  - horizontal: X inside `[R.Left, R.Left + 640)`;
  - vertical: `(Y − Z)` inside `[R.Top, camY + 256)`. This is the original page extended upward by
    `camY − R.Top` (0..36 lines; up to 63 at camY > 148, where R is clamped to the field's bottom; corrected in E19.b). Since `R.Top + 256 ≤ camY + 256` for every camY in 0..175, R's bottom is always
    inside the page.

  So Fill visibility ⊇ Wide ⊇ Classic in both directions: Fill never hides an object that Wide shows.
- **Markers, 07:CC4A:**
  - horizontal: inside R;
  - vertical: the original window `camY + $18 .. camY + $DF`, with its top moved up by the same `camY − R.Top`.
- **Kept the same:** the camera, its clamps and `CameraGoalSide`. The 8-bit `$03AF` is kept as under Wide.
- **Snapshot:** step-state flag bit 3 = Fill; bits 1 and 3 together are rejected. The hash covers the flags whenever
  one is set, as for Wide.
- **Match config:** version 2 with a view-rule byte (0 Classic, 1 Wide, 2 Fill). `Read` rejects anything `Write`
  cannot produce. The lobby and netplay share it as before (`docs/NETPLAY.md`: settings in the snapshot).

### 2. Picture size for a window W × H (client)
- `k` = the largest integer ≥ 1 with `floor(W / k) ≥ 416` and `floor(H / k) ≥ 234`.
  - Canvas `cw = ceil(W / k)`, `ch = ceil(H / k)`, drawn at scale k, centred. The overflow is less than k window
    pixels and is cropped. Square pixels, no bars.
  - When `W < 416` or `H < 234`: a fractional fit of 416 × 234, as `VideoApplier.Layout` does for 16:9.
- The canvas is a column centred in the window:
  - **field area** `dw × dh`, with `dw = min(cw, Rw)` and `dh = min(ch − 50, Rh)`, where `Rw × Rh` is the match
    rule's area (below);
  - the **HUD band**: `dw × 50` directly under the field. The 416-wide HUD panel (E14.f) is centred in it, and
    the band's sides have its background.
  - **The frame** fills the rest of the canvas.
- **Drawn area for camera (camX, camY):**
  - `left = clamp(camX + 128 − floor(dw/2), 0, 1024 − dw)`;
  - `top = clamp(camY + 92 − floor(dh/2), 0, 368 − dh)`.

  These intervals share R's centre and the same clamp range, so the drawn area always lies inside R. Nothing
  outside the rule is ever drawn.
- **Rule areas** `Rw × Rh` (the drawn area is centred in them, with the same formula):

  | Rule | Area | Note |
  |---|---|---|
  | Fill | 640 × 256 | |
  | Wide | 416 × 184 | top `camY`; identical to `WideView` |
  | Classic | 256 × 184 | at `camX`; the left 8 px are masked as now |

  A Fill client in a Wide or Classic match (netplay: the host's config decides) draws that rule's area and the frame
  around it.
- **Screens without a field view** (score sub-screens, menus drawn by the console): the console frame pillarboxed
  as in 16:9 (256 × 234, E11.d), centred in the canvas, with the frame around it.
- **The window changes in a match:** the canvas and the drawn area follow the window at once; the rule does not
  change. The setting itself is read at match start, as in E11.e.

### 3. Numbers for common windows (field area `dw × dh` = what is drawn of R)

| Window | k | Canvas | Field drawn | Frame |
|---|---|---|---|---|
| 1280×720 | 3 | 427×240 | 427×190 | none |
| 1366×768 | 3 | 456×256 | 456×206 | none |
| 1600×900 | 3 | 534×300 | 534×250 | none |
| 1920×1080 | 4 | 480×270 | 480×220 | none |
| 1920×1200 | 4 | 480×300 | 480×250 | none |
| 2560×1440 | 6 | 427×240 | 427×190 | none |
| 3840×2160 | 9 | 427×240 | 427×190 | none |
| 2560×1080 (21:9) | 4 | 640×270 | 640×220 | none |
| 3440×1440 (21:9) | 6 | 574×240 | 574×190 | none |
| 5120×1440 (32:9) | 6 | 854×240 | 640×190 | 107 px each side |
| 1024×768 (4:3) | 2 | 512×384 | 512×256 | 78 lines |
| 1280×1024 (5:4) | 3 | 427×342 | 427×256 | 36 lines |
| 800×600 | 1 | 800×600 | 640×256 | 160 px, 294 lines |

The integer k means that a 4K 16:9 window (k = 9) shows less than 1080p (k = 4). That is the cost of "no strong
scaling".

### 4. Rendering
- The presentation renders the whole rule area R each frame: field, sprites and weather in 640 × 256 under Fill.
- The composer crops the drawn area from R. So the presentation does not depend on the window, and the window
  can change in any frame.
- Cost: 163 840 px against 76 544 (2.14× the 16:9 field view; E11.f measured 0.51 ms per 16:9 view). Leaf i
  measures it.
- Weather must cover R: 640 wide, from `camY − 36`. `WideWeather` today adds one second set of particles for 416;
  it is generalised.

## Hypotheses / open
- The upward extension of visibility (0..63 lines) and the wider horizontal area change AI, contact and terrain in
  the margins, as Wide did. It is a new gameplay rule, not the ROM.
- The frame's art is not decided; leaf h uses a placeholder pattern from original (not ROM) graphics until the
  developer gives the art.
- Lines of R that a window does not show are simulated as visible. A player with a 16:9 window sees 480 × 220 of
  640 × 256. Accepted with option (a).

## Leaves (all `assignee: claude`, ≤ 60 min)

| Leaf | Depends | What |
|---|---|---|
| E19.b | — | Core: `ClassicViewRule.Fill`, `FillView` (R), visibility, markers, snapshot flag |
| E19.c | b | Core: match config version 2 with the view-rule byte |
| E19.d | b | Presentation: field view and sprite layer of the rule area (any size, with top) |
| E19.e | d | Presentation: weather over R |
| E19.f | d | Presentation: fill canvas composition (drawn area, HUD band, frame mask, pillarbox) |
| E19.g | c, f | Client: "fill" setting, scale rule, canvas follows the window |
| E19.h | g | Client: decorative frame (placeholder until the art is given) |
| E19.i | e, g | Frame-time check of fill views, as E11.f |

## Tests
- `python scripts/tasks.py --check`: passes (below in the commit).
