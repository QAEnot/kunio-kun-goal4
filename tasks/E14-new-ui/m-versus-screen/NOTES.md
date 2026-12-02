# E14.m notes

## Files changed
- `src/Game.Core/Flow/MatchStarter.cs`: `Versus(config, rom, seed)` (the RAM the team choice leaves: power-on, family $40 bytes, teams,
  weather, the match reset 05:BB47, then `$58` = 2, `$59` = 3 as 05:8885 sets) and `VersusOver`; `Start` shares the setup (`Prepare`).
- `tests/Game.Core.Tests/Flow/VersusTests.cs`: the screen ends by itself (922 steps, then `$59` = 4: the original's half-time menu), Start
  ends it early (11 steps after the press); the chosen teams are on it.
- `godot/Scripts/Boot/KunioSession.cs`: `VersusState`. `godot/Scripts/Ui/Screens/WeatherView.cs`: `Use` sets it.
- `godot/Scripts/Loop/MatchRunner.cs`: with a versus state the frame source runs it first (no rules, no HUD); when it is over the match's
  source opens (`OpenMatch`, the former set-up code) and held buttons are ignored again.
- `godot/Scripts/Boot/RomPicker.cs`: other start paths clear `VersusState`; the weather smoke runs the versus screen (Start at step 150 ends
  it) and saves `e14m-versus.png`.

## Confirmed
- The animation is the original's 02/03 (`ClassicMenuScreen3`): both emblems and names from `$052C`/`$052D`, the header from `$0529`
  (0: "あじあ かっぷ りーぐ"), and a vehicle that crosses the screen (with `$0529` = 0 a ship; object 1 walks by 05:8F6D speeds,
  object 3 follows). Frames every 100 steps looked at (Nekketsu FC against Korea).
- It ends when `$05D2` ($38) has counted down every 16 frames and the fade-out is done, or on Start.

## Hypotheses / open
- T358 teams use the original's emblems through `Teams.EngineTeam`: both Japans are Nekketsu FC. Whether T358 shows other emblems or
  names on this screen was not looked at.
- The match after the screen starts at once; E14.h (the half settings, as in T358) goes in between, E14.n at half time.

## Tests
- dotnet: Core 602 / 5 skipped, Presentation 176 / 5, Content 52, Oracle 87 / 1, Audio 51; 0 failed.
- Godot smoke `-Play -Skip 3000 -Autoplay`: all KUNIO SMOKE lines ok (the weather smoke includes the versus screen); `-Screen wide -Perf`: over8ms=0, max 6.1 ms.
