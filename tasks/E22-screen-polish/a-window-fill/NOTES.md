# E22.a Every full-screen picture fills the window — notes

## Files
- `godot/Scripts/Video/Backdrop.cs` (new): `EdgeColour` (the most frequent RGB of a picture's two outer columns), `FillPillarbox`
  (a 16:9 non-field picture: bars of the 416-wide canvas take the colour of the middle 256 columns' edges), `Create` (a full-window
  `ColorRect` behind the picture).
- `godot/Scripts/Ui/UiScreenView.cs`: the bars around every menu / intro / title / locker-room screen take its edge colour each redraw;
  the scale is a whole number with integer scaling on (the setting), else fit.
- `godot/Scripts/Video/PpuFrameSource.cs`: `TakenField` (the frame is the match field: `ClassicPresentation.FieldViewRendered`).
- `godot/Scripts/Loop/MatchRunner.cs`, `godot/Scripts/Net/NetMatchRunner.cs`: a backdrop behind the picture; for a non-field frame
  (presentation, versus, goal and halftime boards, results inside the match) the bars and the 16:9 pillarbox take its colour, and
  the Fill view's decorative frame is hidden; field frames keep black bars and the frame.
- `godot/Scripts/Debug/FlowPilot.cs`: `KUNIO_WINDOW_SHOTS=<dir>` saves the whole window (20 frames after each new scene, every 4 s
  of a match) when run with a window.

## Screens and how they are drawn
| screen | drawn by | before | after |
|---|---|---|---|
| intro, title, main menu, team select, settings, weather, locker room and its sub-screens, results | `UiScreenView` (256 × 224 canvas) | integer scale, black bars | bars in the screen's colour (navy, intro/title fade colours) |
| presentation (ship) and versus | match picture + `VersusArt` | 16:9: black pillarbox in the texture and black bars | navy everywhere |
| goal board, halftime board | match picture (score sub-screens) | black | black: their background is NES black ($0F) |
| match field | match picture | unchanged | unchanged (black bars in 16:9 where the window is wider) |

## Decisions
- **Colour = most frequent colour of the outer columns**, per shown frame (fades follow). The NES backdrop index is not enough: the
  menus and the presentation draw T358's navy over it in the client (index ≥ 64 or `VersusArt`).
- **Pillarbox filled in the client, not in Presentation:** a first try filled the 16:9 bars in `ModernView` from the console frame's
  indices and got teal ($0C) on the presentation screen, whose navy is drawn later by `VersusArt`; reverted.
- **Field frames keep black bars** (the decision is about screens; the field has its own views).
- No re-layout (decision 2026-12-09).

## Verification
- Full flow in a real 1920 × 1080 window (`--smoke-flow`, `KUNIO_WINDOW_SHOTS`): `SMOKE FLOW ok`; window shots: intro bars (13, 39, 65),
  title (0, 28, 58), team select (24, 60, 92) = the picture's background; presentation screen navy edge to edge (the first run
  showed teal bars, fixed); goal board black (its background).
- `Game.Presentation.Tests` view tests 40/40 (before the ModernView change was reverted; it is unchanged now).
- Client build, client smoke by `task.py finish`.
- Not run: a 4:3 window (the flow uses the developer's saved window settings, fullscreen 16:9 here).

## Open questions
- The goal and halftime boards stay black around: their own background is black. E22.c redraws the goal screen as T358.
- With integer scaling on, a 1080-line window shows menus at ×4 (896 lines) with coloured bars above and below.

## Handoff
E22.i next (red chosen items, stats view keeps the team).
