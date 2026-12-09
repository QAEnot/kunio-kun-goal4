# E20.m notes: netplay Tactics phase on the game's locker room

## What changed
- `godot/Scripts/Net/LobbyScreen.cs`:
  - One overlay per phase over the plain lobby: Team select is `NetTeamSelectView` (E20.l); Tactics is `NetLockerView`
    and, from it, `NetKitView` and `NetTacticsView`. A Leave room button sits in the corner.
  - `NetWishes` lives for the Tactics phase and is ticked each frame.
  - The host starts the match by itself once every human is ready and the kits do not clash, once per LobbyState. This
    matches offline, where the last captain's В игру starts the match.
  - The temporary kit buttons (E20.k) and the `net.kit` text are removed.
- `godot/Scripts/Net/NetWishes.cs` (new): the captain's wishes for Tactics.
  - The wishes are the line-up (MenuEdit 5, payload helper `Payload`), the kit (MenuEdit 3) and ready / not ready.
  - It sends one at a time in that order, again after 400 ms or a new LobbyState, until the lobby has it.
  - A human who is not a captain is made ready.
- `godot/Scripts/Net/NetLockerView.cs` (new): `LockerRoomScreen` for the own side.
  - The captain (pad 0) has Тактика, Форма (with T358's image) and В игру.
  - В игру wishes ready and is refused while LobbyState reports a kit clash: the red line shows and the cursor goes to
    Форма (E20.g's behaviour, `PlayBlocked`).
  - Тактика and Форма take the ready mark back.
  - The status line reads "Готов, ждём остальных" when ready. A player who is not a captain watches ("Ждём
    капитанов"), with no input.
- `godot/Scripts/Net/NetKitView.cs` (new): `KitScreen` with the lobby's pick. Each change is wished and saved for the
  team (not in the smoke). The red line follows the opponent's pick in the newest LobbyState.
- `godot/Scripts/Net/NetTacticsView.cs` (new): `TacticsScreen` with the lobby's line-up. Its result is wished as
  MenuEdit 5.
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs`: `Status`, a line under the box when nothing is refused.
- `godot/Scripts/Ui/Screens/KitScreen.cs`: the doc comment's mojibake left by E20.j is repaired (UTF-8 Russian again).
- `data/text/*.json`: `net.locker_ready` and `net.locker_watch` added, `net.kit` removed.

## Findings and hypotheses
- The game plan ("План на игру", `$05D3`) is not in the network match: MenuEdit 5 carries only the line-up. A
  protocol change is needed if the plan should travel; it is not part of this task.
- Weather, Music and Info stay disabled in net mode. Weather and music are the host's settings in the Room; the match's
  tune is not in the protocol.
- A clash that starts after a captain is ready keeps the ready mark. The host's start is refused ("kits clash") until a
  captain changes the kit; the change wish clears the ready mark first.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.
- `--smoke-netplay` (direct run, output to a file):
  - Result line: `KUNIO SMOKE NETPLAY hashes-equal … kits=picks 5B11/3A3A clash-held=True`.
  - The log shows "Teams on the game's screen", then "Locker on the game's screen".
  - Screenshot `e20m-net-locker.png`: the locker room with Тактика, Форма and В игру enabled.
  - The pilot's StartMatch and the host's own start both go out; the later one is refused "not in tactics", which is
    harmless.
- Godot smoke (`task.py finish`).

## Handoff (E20.n)
- The smoke still steers the lobby with protocol pilots. E20.n should press the pads on these screens instead:
  - В игру refused on a clash.
  - Форма changes the shirt.
  - В игру is accepted after the change, and the match starts in the chosen kits.
