# E25.r notes

## Changed
- `godot/Scripts/Net/BreakWait.cs` (new): fills the room's info screen (`RoomInfoScreen`, the UI kit of E22.l) for a held break:
  title Перерыв; "Капитан <name>: готов / в раздевалке" for each human captain (left side first; the slot's Ready from E25.q);
  "Нет на месте:" with the absent humans (Players health 1-3) in red, the rule (a team waits until most of its players choose to
  play on) and the own vote; actions: the vote (only while somebody is absent; the first press is "play on", waiting is the default)
  and Выйти из комнаты.
- `godot/Scripts/Net/NetMatchRunner.cs`: the Godot button panel is gone; the break shows Locker / Tactics for a captain not ready yet,
  the waiting screen for a ready captain and every other human (it replaces E25.q's watched locker room for non-captains). Leave =
  `NetSession.Leave()` and the join screen, as the settings overlay's Покинуть комнату. The own vote is kept on the client, reset
  when the break ends.
- `data/text/{ru,en}.json`: `net.break_*` strings for the screen.

## Decisions
- "Готов" of the developer's list is the locker room's В игру (there is no way back on the server: E25.q); the waiting screen shows
  it per captain rather than offering it again.
- The other humans' votes are still not sent by the server (NETPLAY.md §10); only the own vote is shown. Absent humans are listed
  without their team (a dropped player's kept number is not in LobbyState).

## Tests
- Client builds (0 errors); the smoke by `finish`. Not seen on screen: the net smoke does not reach half time; the developer's
  two-client test is the check.
