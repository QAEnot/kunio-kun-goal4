# E20.g notes

## Files
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`: with both sides done, player 1's A/Start does not start while `Clash` (the red
  line of E20.i stays); a side steps back with B and changes its kit.
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs`: `PlayBlocked` (Func<bool>), `Refused`, event `PlayRefused`. В игру while blocked:
  no `Chosen`, the cursor goes to Форма (when offered), the red `teams.kit_clash` line under the menu box.
- `godot/Scripts/Ui/Screens/LockerRoomView.cs`: before the first half `PlayBlocked = MatchKitChoice.Clash(config)`; the refusal is
  logged (`Locker room: kits clash (…), В игру refused`).
- `godot/Scripts/Boot/MatchKitChoice.cs`: `Clash(config)` (both picks made for the config's teams and clashing, T358 image only);
  `Avoid(config, changed, seed)` (a computer opponent whose pick now clashes takes a new random one); `Build` with T358's image wears
  the picks as they are: `KitClash.Resolve` (guest's second kit / darkened) only on the no-T358 named-kit path.
- `godot/Scripts/Ui/Screens/KitView.cs`: after a change, `Avoid` (a computer side moves aside, logged).
- `godot/Scripts/Boot/RomPicker.cs`: smokes (below).

## Confirmed
- Team select: two humans, same shirt, both done → A and Start refused (no `Done`); B, B, Right, A, A, then A → starts (1 Done).
- Locker room: blocked → no `Chosen`, `Refused`, cursor on Форма; screenshot `artifacts/e20g/e20g-locker-clash.png`.
- Kit menu: two humans → clash stays and `MatchKitChoice.Clash` is true; vs a computer side `Avoid` re-rolls it, no clash.

## Not done (handoff)
- Netplay (steps 3-4 of the card) is not changed: the lobby still uses the named kits (MenuEdit 3) and the server's
  `KitRules.Classic` auto-resolve. Blocking the start there now would make a same-team netplay match unstartable when a team has
  one named kit (the usual case). It belongs with moving netplay to T358's kit picks (16 colours, always resolvable): a follow-up
  task "netplay kits from T358's table, Start refused on a clash (LobbyState reason), NETPLAY doc".

## Tests
- `python scripts/task.py test Game.Presentation.Tests "KitClash|KitPick|MatchKits"`: 7 of 7 passed.
- `./scripts/Test-GodotClient.ps1`: SMOKE OK (TEAM SELECT, LOCKER ROOM, KIT).
- `./scripts/Test-GodotClient.ps1 -Flow`: `KUNIO SMOKE FLOW ok: 0-8, winner 2, locker rooms 2`.
