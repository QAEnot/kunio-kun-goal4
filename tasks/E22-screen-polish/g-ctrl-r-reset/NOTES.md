# E22.g notes

## Files
- `godot/Scripts/Boot/ResetKey.cs` (new): a node on the tree's root (installed once by the boot scene, ProcessMode
  Always): Ctrl+R (`_Input`, not a repeat) → `Request()`. Before the game data is loaded nothing happens. Offline:
  `Reset()` at once. With a client or a host in this process: a ConfirmationDialog (Сброс / Выйти / Остаться); Выйти
  resets. `Reset()`: `NetSession.Leave()` (also stops a host), `KunioSession.ResetGame()`, unpause, title screen.
- `godot/Scripts/Boot/KunioSession.cs`: `ResetGame()`: the held match disposed, config/start/versus state, pad humans,
  kit names and picks, main menu choice, series, next-match configs, last result, locker room half/turn/music,
  tactics plans back to the defaults. The pack stays loaded.
- `godot/Scripts/Boot/RomPicker.cs`: installs ResetKey; `--smoke-reset` for the flow smoke.
- `godot/Scripts/Debug/FlowPilot.cs`: with `--smoke-reset` a real Ctrl+R key event on the first team select and 3 s
  into the first match; each must open Title with the state cleared; result `resets=menu,match`.
- `godot/Scripts/Net/NetSmoke.cs`: at the end Ctrl+R must open the question (`reset=asks`), then Остаться.
- `data/text/ru.json`, `en.json`: `reset.*`.

## Decisions taken here
- Reset goes to the title screen (not the intro), as the card says; the menus start from their defaults (the console's
  Reset clears RAM): the last main menu choice and the series are dropped. Settings (options, saved kits) stay.

## Hypotheses / not checked
- The confirmation dialog is a native Godot ConfirmationDialog (not the NES UI kit); E22.e/f may restyle it.
- Pressing Выйти in the dialog (the net reset itself) is not driven by a smoke; it calls the same `Reset()`.

## Tests
- Flow smoke `--smoke-flow --smoke-reset`: ok, resets=menu,match, screens Intro > Title > MainMenu > TeamSelect > Title
  > ... > MatchRunner > Title > ... > Results.
- Netplay smoke: hashes-equal, reset=asks, draft=ok, fill=ok, settings=ok.
- Game.Content.Tests FontTests|TextTests 12/12.
