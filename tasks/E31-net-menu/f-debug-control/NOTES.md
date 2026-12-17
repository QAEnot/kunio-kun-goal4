# E31.f Notes: the player decides for everybody

Implemented in the branch of E31.e (see its NOTES.md).

## How it works
- `NetSession.Acting`: the client the lobby's screens draw and send for, the player's own or a bot captain's. The draft, team select,
  locker room, kit and tactics views take it instead of `Client`. `LobbyScreen` makes its screen again when it changes and keeps one
  `NetWishes` per captain. The server is unchanged.
- The control moves **by itself** to the captain the room waits for (`DebugControl`: reset answer, owed pick, turn, then who is not
  ready). By hand: Tab or the button «Управление: name (Tab)»; a manual switch stays until the room waits for somebody else. Only
  captains are offered: nobody else decides anything.
- A switch waits until that client has the newest LobbyState (a lagging bot's screen would open on the last phase).
- `DebugFollower`: players without the captaincy ready themselves; a bot captain sends EndBreak in a held half break, else the match
  would stop at half time.
- Готово of the draft does nothing until every bot has joined (the button shows «Боты подключаются: n / N»); before, a quick Готово
  closed the draft without side 1.
- «Пинг и потери» (top right): `NetDebugLagView`, changes go to `LagTransport.Set` at once and are stored. Lobby only, not in the match.

## Tests
- `Game.Net.Tests` filter Debug: 11/11 (DebugControl over the real `Lobby` with 2, 4, 5 and 12 players up to CanStart; manual switch;
  reset; DebugFollower over a ServerCore with a held break).
- `--smoke-netdebug`: all by pad presses on the real screens (debug screen, lag panel, draft for both captains, teams, locker room), then
  the match: 3 bots 10 s and 11 bots 30 s at 120/20/5: all clients' hashes equal the host's (28 and 324 compared), RTT 138-160 ms, no
  resync. The smoke also checks that the lobby's buttons fit the default 1024 px window.
- `--smoke-netplay`: exit 0, hashes-equal.

## Not checked
- By eye in a real window: the two Godot buttons top right (headless has no picture of them), Tab on a keyboard.
- A whole debug match with a half break in the client (the break rule itself is covered by DebugFollowerTests).
