# E4.8 notes

## Files
- `godot/Scripts/Video/PpuFrameSource.cs`: `PowerOn(rom, chr)` — zero RAM, `ClassicPresentation.PowerOn` (the first
  palette upload reaches the PPU), no `InterruptsFromState`: the setup of MesenStartScreensTests.
- `godot/Scripts/Boot/KunioSession.cs` (`PowerOn`), `godot/Scripts/Loop/MatchRunner.cs` (power-on or capture; the smoke
  line now prints the screen), `godot/Scenes/Boot.tscn` + `godot/Scripts/Boot/RomPicker.cs` ("Play", enabled once the
  pack or ROM is loaded; `--smoke-play`), `scripts/Test-GodotClient.ps1` (`-Play`, `-Autoplay`; colour threshold 4
  with `-Play`: title and menus use fewer colours than a match).
- `src/Game.Core/ClassicMatchStep.cs`: `Pause` = 07:CB5F..CBC6 (league code via 07:CBC7, sound $38, score tiles CB07,
  blank tiles C654) and `KickoffDelay` = 07:C87B, replacing two external leaves. Both were recorded as the Core
  frontier in E8 (ROM_DATA.md, E8.a/E8.c notes) and never ported: Start in a match, and $5C bit 5 at a kickoff,
  stopped the game.
- `tests/Game.Core.Tests/ClassicPauseTests.cs`: 4000 ROM calls each (CB5F: code advanced/entered/complete/reset,
  league and not, tiles shown and blank; C87B: counting, ended, flag clear).
- `tests/Game.Presentation.Tests/PackStartTests.cs`: power-on lockstep on the full ROM and on the pack's sparse ROM
  (`data/rom-ranges.json` + whole CHR) through `ClassicPresentation`; RAM and every frame equal after every step.

## Confirmed
- Pack = full ROM, presentation included: default 30,241 steps with `KUNIO_PACK_STEPS=30000` (4 league matches: half times 00/07..0C, match ends
  00/0A, tally 02/0E, league menu 02/0D; pause and resume at match steps 300/420), other-teams, two-humans, rain
  (route + 1500 match steps each), neutral title/demo 3500 steps. No byte missing from the pack. The regular run
  uses 12,000 match steps for default (first match end at 9,400, tally 02/0E).
- Client smoke on the pack: `-Play` (title, 01/03 after 3 s), `-Play -Skip 3000` (random pads through the menus into
  play, 00/02), capture start unchanged; exit 0 each.
- Full solution tests green.

## Not verified
- Not played by hand (keyboard, real time, sound) — the developer's check.
- The results screen 3 (end of a league) was not reached in the pack run.

## Handoff
- Developer check: boot screen → Play → title, Start, menus, a match, Start for pause.
