# E14.f notes

Files: `src/Game.Presentation/Modern/Hud.cs` (new: `Hud`, `HudLabels`), `ModernView.Compose(..., Hud)` and `ModernView.Attach`,
`ClassicPresentation.FrameRam` / `FieldRendered`, `FieldLayer.Version`; client: `PpuFrameSource.Hud`, `MatchRunner` (16:9 only),
`ClientText.Hud` (labels from `hud.*`, font from the packs, warm-up); `data/text/{en,ru}.json` (`hud.*`); tests
`tests/Game.Presentation.Tests/Modern/HudTests.cs` (5; the test project now references Game.Content).

Layout (416 x 50 under the field, after T358's screenshot gbCl9D9pjH): left panel 112 px: "Время" (paused: "Пауза" + the human number
of the pad that paused; countdown: "Время 4..1"), the half 1-4 in a box + m:ss, "Счёт", "и" game score (BCD $052E-$052F), "м" series
wins (when the host sets `SeriesWins`); centre: the field at 1/8 (128 x 46, a pixel a tile), humans' numbers on their team colour, bot dots,
the ball; right panel: Ветер (+ arrow), Влага, Дождь, Гроза, Смерч with 4-bar meters. 4:3 keeps the original status bar.

How the map is made: when the field's map is built (`FieldLayer.Version`), the share of pixel values 0-3 of each tile is counted (once per
tile id); on every palette change the map is coloured with the current palette, so it fades with the field. A tile shows its main colour,
or the palette's lightest colour (the lines: $30 on grass, $37 on ground) when it has 3+ such pixels. Counting runs in the field render
hook, because when the frame is composed the status bar's CHR banks are mapped.

Choices (not from T358, to confirm by the developer):
- meters 0-4: wind = strength $05FD (0-9) (s + 1) / 2; humidity $05FB bits 4-6 (0-5) x 4 / 5; rain = rain level $0494 only while it
  rains ($0466 = 2); storm, tornado = the settings of $0495 (0-3 -> 0, 1, 3, 4). Wind arrow by $05FE (6 directions), our own glyphs;
- team colours fixed ($16 left, $12 right) until E16 gives kit colours; the human marker is the number on a team-coloured box;
- English labels in capitals: TIME, SCORE, G, M, PAUSE, WIND, HUMIDITY, RAIN, STORM, TORNADO.

Not done: series wins and pad humans are not fed by the client yet (it runs the original flow; E14.g wires MatchStarter/Series); T358's own
HUD tiles (page $6000: frame, wind arrows, meters) are not used — our drawing is close; the pause shows the pad's human number.

Performance: `Test-GodotClient.ps1 -Perf`: over8ms=0, max 8.0 ms (at 01/03, no HUD there). A 12-14 ms frame at the first wind arrow was
JIT compilation; `Hud.WarmUp` runs every branch once when the client creates the HUD.

Tests: Presentation 160 passed / 5 skipped (5 new); Core 600/5, Content 52, Oracle 87/1, Audio 51; 0 failed. Godot smoke
`-Play -Skip 3000 -Autoplay`: ok; `-Perf`: ok.
