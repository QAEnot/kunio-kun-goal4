# E30.u notes

## Files
- `src/Game.Presentation/Modern/WaitingLayout.cs`: progress in KB below 1 MB (the unit goes by the total).
- `godot/Scripts/Ui/Screens/WaitingScreen.cs`, `WaitingView.cs`: the footer is wrapped, not cut; figures settable any time, each side on
  its own (`WaitingView.SetFigures`); `wait.progress.kb`.
- `godot/Scripts/Net/InfoSpectator.cs`: `Figures` from RoomInfo's teams; footer text `net.info.version`. `LobbyScreen.cs` uses it.
- `godot/Scripts/Net/NetSession.cs`: `StartHost` gives `ServerOptions.TeamName`; the empty `PrepareOwnUpdates()` and its call in
  `JoinScreen.cs` removed.
- `godot/Scripts/Net/NetSmoke.cs`: the watch step also checks the mod team's name, both figures, and a team this client lacks.
- `data/text/ru.json`, `en.json`: «Комната {0}, вы зритель», «Загрузка {0} / {1} КБ».

## Confirmed (pictures of the netplay smoke looked at)
- `e30o-watch.png`: «Япония 1 0:0 Волки» (was BRAZIL), figures of both teams, the whole footer «Комната 0.1.1, вы зритель».
- `e30o-mod.png`: «Загрузка 0.7 / 1.6 КБ» (was 0.0 / 0.0 МБ).
- `e30u-watch-lacks.png`: a mod team the client lacks: no figures on its side, the rest in its place.
- Menus are always drawn on 256 x 224 (16:9 adds bars): the runs with `-Screen classic` and `-Screen wide` give the same pictures.

## Decisions
- The footer text is shorter besides being wrapped: a second line would take a row of the names (six a side).
- A mod team's figures need its registry number AND the name the server sent: other mods number other teams.
- A mod team has the host's language name; classic teams stay in the reader's language. The kits are the default ones: RoomInfo has none.

## Hypotheses / not verified
- `LobbyScreen`'s own Watch overlay is not run by the smoke: its view is filled by the same calls (as in E30.o).
- A mod team's own art on the Watch overlay: the smoke's mod team has the look of Brazil.

## Tests
- `Game.Presentation.Tests` "Waiting": 15/15 (3 new cases). `Game.Content.Tests` "Text|Strings": 9/9.
- `Test-GodotClient.ps1 -Netplay -Shots`: 3 runs (classic, wide, the final code), exit 0, `watch=ok`, `mod=ok`.
- Client build 0 warnings, 0 errors.

## Handoff
- None; E30 has no open leaves.
