# E20.n notes

## Files
- `godot/Scripts/Net/NetSmoke.cs`: the own client is driven through the game's screens from Team select on (`Drive`, a press every
  other frame on pad 0); the own `LobbyPilot` acts in the Room only (`HoldsOwnPilot`); the second captain puts on side 0's shirt
  (shorts 0, keeper $11) once in Tactics; `KitCheck` requires: clash seen in Tactics, В игру refused, kit changed, Start's side-1 pick
  is the second captain's, the side-0 pick no longer clashes, Start's kits = the table's kits of the picks, both clients' Start equal.
- `godot/Scripts/Net/LobbyScreen.cs`: in the smoke the overlays do not read pads and `NetSmoke.Drive` feeds them; screenshot
  `e20n-net-locker-refused.png`.
- `godot/Scripts/Net/NetSession.cs`: comment of the pilot hold.
- `godot/Scripts/Ui/Screens/KitScreen.cs`: the last mojibake in a comment (◀ ▶) repaired (E20.m missed it).

## The run (driven by presses)
1. Team select (`NetTeamSelectView`): A on the team under the cursor (team 0), the field shirt is changed while it clashes with side
   1's kit, A (field), A (keeper) -> ready; the pilot of "two" picks team 5 after side 0 is done.
2. Tactics: "two" wears side 0's shirt -> `KitClash`; own locker room: В игру -> refused (red line, cursor on Форма), A on Форма ->
   `NetKitView`: Right on the field shirt until no clash, B back -> new locker room, В игру once the lobby has no clash -> ready; the
   host's `StartWhenReady` starts the match.

## Confirmed
- The full net flow of E20.l/E20.m works through the screens' own input path (UiScreen.Update), not only through protocol edits.
- The log shows: Teams / Locker / Kit / Locker on the game's screen, "В игру refused", "kit: side 0 wears 0100".

## Tests
- Netplay smoke, 3 runs: `hashes-equal ... kits=picks 0100/0011 clash-held=True refused=True changed=True table=True both-clients=True`.
- Screenshot `e20n-net-locker-refused.png`: red "kits clash" line, marker on Форма.
- Client build 0 errors, 0 warnings.

## Handoff
- Without T358's image the run takes the no-kit path (В игру at once) and prints `kits=no-table`.
- Next: E24 (captains' draft); E24.a asks the open points first.
