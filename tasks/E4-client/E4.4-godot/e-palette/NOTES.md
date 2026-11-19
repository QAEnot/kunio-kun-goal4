# E4.4.e notes

## Files
- `godot/Scripts/Video/NesPalette.cs` — 192-byte palette, indices → RGB.
- `godot/Scripts/Video/PpuFrameSource.cs` — owns the match RAM and `ClassicPresentation`; one step at a time, its
  NMI frames queued.
- `godot/Scripts/Loop/MatchRunner.cs` — one PPU frame per console frame; a step when the queue is empty (the pacing of
  07:C478). PPU picture with a palette, RAM debug view (E4.4.d) without one.
- `godot/Scripts/Boot/KunioSession.cs`, `RomPicker.cs` — `Chr`, `Palette` (from the pack), `--smoke-skip <n>`,
  `--smoke-autoplay`.
- `godot/Scripts/Debug/AutoPads.cs` — the input generator of the Core tests (development / recording only).
- `research/mesen/palette_dump.lua`, `scripts/Export-MesenPalette.ps1` — measure Mesen's palette into
  `artifacts/palette/mesen.pal` (private).
- `src/Game.Content/Packs/ClassicPackBuilder.cs`, `tools/Kunio.PackBuilder` — `--palette` adds `palette/nes.pal`.
- `src/Game.Core/Sound/ClassicNmi.cs`, `ClassicScreenLoad.cs` — new sink event `IClassicFrameSink.ScreenLoad` (default
  no-op) at the entry of 07:E828; `ClassicPresentation.ScreenLoad` draws it with the E4.3.u port on a RAM copy.
- Tests: `MesenPaletteTests`, `PackBuilderTests.PaletteIsAddedAsDisplayData`, `ClassicPresentationTests` (screen loads).

## Deviation from the card (developer decision not needed, documented here)
- The palette is not committed to `godot/Assets/Palettes/`. `docs/CONTENT_PACKS.md` §3.3 already puts the classic
  palette into the pack (`palette/nes.pal`), which keeps third-party data out of the repository. The client reads
  `ResolvedContent.SystemPalette`.
- The palette is measured from Mesen instead of exported by hand (the card's `needs: user`): every palette RAM byte
  is set to one index for a frame and Mesen's screen buffer is read (all 61 440 pixels had one colour for each of
  the 64 indices). Two runs gave the same file (sha256 `1b553a30…`).

## Verified
- `MesenPaletteTests`: 34 Mesen PPU dumps, 2 088 960 pixels rendered by our PPU + this palette equal Mesen's screen
  exactly (20 distinct indices occur in the dumps).
- Pack rebuilt with the palette: gameplay hash unchanged `176169a5…`; presentation hash changes.
- `Test-GodotClient.ps1`: OK without a capture; with `-Capture a5-field-a` (skip 450 steps with the test generator):
  `KUNIO SMOKE INPUT … x 496 -> 622 … OK`, `KUNIO SMOKE PPU nonblack=49888 colours=8`, 19.6 steps/s.
- Recording (Movie Maker, 60 s, 1024×720): 1202 steps at 20.0/s, 0 dropped frames; frames extracted from the AVI
  show the field, players, ball, HUD and the KICK OFF banner. File: `artifacts/video/prototype-ppu.avi` (private).
- Goal cut-scene screens (07:E828) are drawn now (crowd, scoreboard, logo); `ClassicPresentationTests` asserts
  screen loads > 0.

## Not verified / known gaps
- Not looked at in a real window by a person (headless and Movie Maker only).
- A capture state has RAM but no VRAM/palette: the picture appears after the first kickoff setup. Smoke and recording
  fast-forward with the test generator to get there.
- The score text on the goal scoreboard is missing (far call $05 after the screen load draws it; not hooked).
- ROM mode has no palette (shows the debug view) unless a pack palette is loaded.

## Handoff
- E4.6.c now depends on E4.4.e (both edit `MatchRunner.cs`): audio goes into the same per-step loop.
- E10 (export): ship the pack with `palette/nes.pal`.
