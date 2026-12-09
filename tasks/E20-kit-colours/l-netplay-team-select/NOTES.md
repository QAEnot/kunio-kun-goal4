# E20.l notes: netplay team select on the game's screen

## What changed
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`: a net mode (`UseNet(ownSide, host)`).
  - Pad 0 steers only the own side (when this client is its captain) and, on the host, a side without humans. The order
    is the server's: the first steered side that is not done, so side 0 picks first.
  - Side 1 cannot pick until side 0 is done. Nothing starts here, and the autoban question is not asked.
  - The choices are raised as events: `NetPicked`, `NetUnpicked`, `NetKit`, `NetReady`. A step back from done raises
    ready = false.
  - The server's state comes in through `Rebase(series)` and `ShowSide(side, team, kit, stage)`.
  - A computer side's kit is not drawn here: the server draws it.
- `godot/Scripts/Net/NetTeamSelectView.cs` (new): the screen inside the lobby.
  - It turns the screen's events into wishes: team pick, kit, ready. It sends one wish at a time, again after 400 ms or a
    new LobbyState, until the lobby has it (a stale edit is refused and sent again).
  - Each LobbyState comes back onto the screen. A side steered here keeps its own state once the player touched it;
    before that it shows the lobby's state, so the smoke's protocol pilots still work.
  - A human who is not a captain is made ready at once.
  - The captain's saved kit for the team is the start, as offline (`MatchKitChoice.Saved`, else the side's default).
    The finished kit is saved (not in the smoke).
- `godot/Scripts/Net/LobbyScreen.cs`:
  - In the Team select phase the view covers the lobby, with a Leave room button in the corner.
  - The old team OptionButton is gone. The temporary kit buttons are left in Tactics only, until E20.m.
  - Smoke screenshot `e20l-net-team-select.png` once side 0 has picked.
- `godot/Scripts/Net/NetSession.cs`, `NetSmoke.cs`: `SendSavedKit` and `SavedKits` removed; the screen sends the saved
  kit now.
- `data/text/*.json`: `net.team` removed (unused).
- `godot/Scripts/Boot/RomPicker.cs`: the team select smoke checks the net mode. Pad 1 is ignored, side 1 waits for
  side 0, the pick, kit and ready are raised for side 1 only, nothing starts, and B raises ready = false.

## Findings
- The protocol of E20.k is enough: a pick taken back with B stays on the server (there is no "unpick" message) until the
  captain picks again. The server still holds side 1 until side 0's captain is ready again, so this is harmless.
- In the smoke both captains are pilots that pick and ready in one pass, so Team select lasts only a few states. The
  screenshot is taken when side 0 has picked.

## Open / handoff
- Autoban in netplay: no client sends MenuEdit 4 yet (this was already so before this task). The lobby's series carries
  the bans once drawn. To wire with E22.l or a small task.
- B with nothing picked does nothing in net mode. Leaving is the corner button until E22.f (Esc and settings).
- E20.n drives the smoke's kits through the screens (pads) instead of protocol pilots.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.
- Godot smoke (`Test-GodotClient.ps1 -Pack classic`): SMOKE OK, `TEAM SELECT ok` with the net checks.
- `--smoke-netplay` (direct run, output to a file), three runs:
  `KUNIO SMOKE NETPLAY hashes-equal … kits=picks 5B11/3A3A clash-held=True`. The log shows "team select on the game's
  screen". The screenshot shows side 0's pick (▶) and side 1 waiting (marker 2).
