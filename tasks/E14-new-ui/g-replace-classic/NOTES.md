# E14.g notes

## The flow
Boot (the pack loads) -> main menu -> team select -> match settings -> weather -> the versus screen -> locker room (each human captain)
-> first half -> locker room -> second half (-> overtime halves with their breaks) -> results -> team select (the series goes on).
- Boot: "Play" opens the new main menu. A player's (release) build goes there by itself once the pack is loaded; the boot screen
  stays for a missing pack and, in debug builds, the developer's options: "the original game (original menus)" (power-on, E4.8) and
  the start from a Mesen capture. The original's menus and title remain in Core with their tests (not changed).
- Results (`ResultsScreen`): both teams with their goals, the winner or a draw, the series score; A or Start: the next pick.

## Smoke `-Flow`
`./scripts/Test-GodotClient.ps1 -Flow`: `FlowPilot` drives the real scenes with presses (1 against CPU, no overtime or penalties),
the match with random pads (`AutoPads`), Godot at `--fixed-fps 15` (4 console frames a Godot frame, unthrottled). A whole game takes
about 70 s. Runs: `0-9` and `3-2`, both with screens MainMenu > TeamSelect > MatchSettings > Weather > MatchRunner > LockerRoom >
MatchRunner > LockerRoom > MatchRunner > Results. Frame: `artifacts/screens/e14g/e14g-results.png`.

## Not as the card says
- CPU against CPU cannot start: `MatchStarter` needs at least one human (four-pad line-up; the main menu allows it, the weather
  screen then says "Пока нельзя"). The smoke plays 1 against CPU with random pads instead. Supporting CPU vs CPU needs 05:BB84's human
  slot loop with `$5D` = 0 looked at (it runs once).

## Tests
`-Flow` ok; `-Play -Skip 3000 -Autoplay` ok; the standard smoke ok; full dotnet tests (numbers in the merge report).
