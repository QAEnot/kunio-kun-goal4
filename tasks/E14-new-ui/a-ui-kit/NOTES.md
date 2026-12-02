# E14.a notes

Files (godot/Scripts/Ui/, plain C# except the view): `UiCanvas.cs` (`UiCanvas`, `UiColors`), `UiElements.cs` (`UiElement`, `UiLabel`, `UiHeader`,
`UiOptionRow`), `UiScreen.cs` (base: focus, navigation, owners, events, language rebuild), `UiDemoScreen.cs` (test screen), `UiScreenView.cs`
(Godot: canvas -> pack palette -> texture, whole-number scale, pads), `UiDemoView.cs` + `godot/Scenes/Ui/UiDemo.tscn`; `RomPicker.UiSmoke`;
strings `match.*` (half time, bot speed, humidity); `T358Font`: the header ball (page $4000 tile 4 -> U+26BD); T358-FONT.md.

Kit:
- Canvas 256 x 224 NES pixels (the T358 screens), colours: background $01, chosen value and headers $30, other values $1C (nearest Mesen colours
  to the screenshots; T358's emulator palette is a little different).
- `UiHeader`: ball + text centred (main menu), or text between dotted lines (weather screen). `UiOptionRow`: optional label, values one space
  apart, chosen white, others teal; the focused row has a dotted line under its chosen value (our choice: the screenshots show no focus mark
  except a dotted underline under an edited digit).
- Navigation: up/down focus (wraps), left/right value (stops at the ends), A `Confirmed(pad)`, B `Back(pad)`; held directions repeat after
  20 frames every 6; only pads in `Owners` steer (player 1 by default; a team screen sets its captain's pad).
- All text from the string tables, drawn with the pack font; no Godot theme or font in these screens. Without a pack palette (ROM mode) a grey
  fallback palette is used.

Not done: the screens themselves (E14.b-e, h); the demo screen is reachable only from the smoke (UiDemo.tscn).

Tests: Godot smoke `-Play -Skip 3000 -Autoplay`: UI ok (draws, owner-only input, clamp, repeat, wrap, A/B, relabel to English), match ok.
dotnet: Core 600/5, Presentation 160/5, Content 52, Oracle 87/1, Audio 51; 0 failed. The local classic pack was rebuilt (font with the ball).
