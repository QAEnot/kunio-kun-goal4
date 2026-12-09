# E5.s notes

## Files
- `godot/Scripts/Ui/Screens/RoomSettingsScreen.cs` (new): the room's match settings in the UI kit: mode grid with
  +penalties/+overtime (as the main menu), half time 2-10 min, bots, humidity 0-100 %, view 16:9 / 4:3, super shots
  original / hack. `ToConfig()` keeps every other field of the room's config. Read-only for non-hosts (no focus;
  A/B/Start leave; follows each LobbyState via `Show`).
- `godot/Scripts/Net/NetRoomSettingsView.cs` (new): the screen over the lobby; Start raises `Save(config)` and `Close`.
- `godot/Scripts/Net/LobbyScreen.cs`: Overlay.Settings in the Room phase; button «Настройки матча» right of Leave while
  the draft is shown; `SendSettings` sends MenuEdit Settings on each new LobbyState until the room has them (a stale
  revision is refused by the server), at most 20 tries, dropped when the Room phase ends; room info shows half time,
  view and bots.
- `godot/Scripts/Net/NetSmoke.cs`: the host opens the settings first, moves the half time one minute up on the pad,
  Start; result `settings=ok N min` (fails otherwise); screenshot `e5s-net-settings.png`.
- `data/text/ru.json`, `en.json`: `net.settings.*`.
- `tests/Game.Net.Tests/Lobby/LobbyTests.cs`: `TheHostEditsTheMatchSettingsInTheRoom`.
- `docs/NETPLAY.md`: E5.s row.

## Confirmed
- The server already applied MenuEdit Settings (host, Room phase, `ConfigEdit.Settings`: people, teams and line-ups
  stay); only the client was missing. No protocol or game version change.
- Netplay smoke (pack classic): `hashes-equal ... draft=ok ... fill=ok 298/0 settings=ok 3 min`.

## Hypotheses / not checked
- PK tournament / PK training in a network match were never run over the net (the lobby's flow assumes a match).
- The read-only screen (non-host) is not driven by the smoke.
- Weather (rain, wind, surface, lightning, tornado) stays at the defaults (not on the screen).

## Tests
- Game.Net.Tests LobbyTests 25/25; Game.Content.Tests FontTests|TextTests 12/12; client build; netplay smoke ok.

## Next
- Weather in the room settings if wanted; check the PK modes over the net.
