# E31.e Notes: debug mode screen and start

Done together with E31.f in one branch: with two or more bots the draft cannot be closed until somebody picks for the bot captain, so
E31.e alone would have merged a room that cannot start.

## Files
- New `src/Game.Net/Client/DebugRoomSettings.cs`: count 1-11 (default 3), per bot ping 0-1000 by 10 (60), jitter 0-500 by 5 (10), loss
  0-50 % (0); `ApplyToAll`; sections `debug` / `bot.N`; `Names(count, seed)`: two syllables, sometimes an "n", + `_b`.
- New `godot/Scripts/Ui/Screens/NetDebugMenuScreen.cs`, `godot/Scripts/Net/NetDebugScreen.cs`, `godot/Scenes/NetDebug.tscn`: opened by
  Дебаг-режим on the network screen. On a bot row Left/Right change the value, A goes to the next column. Stored in
  `user://netdebug.cfg` on every change. The player's name comes from the network screen; the port is free, the key random.
- New `godot/Scripts/Net/NetSession.Debug.cs`: `StartDebug`, `DebugBot`, `Bots`. The bots join after the player is welcomed, so the player
  captains side 0 and the first bot to arrive side 1. Each bot is a `NetClient` over UDP loopback in a `LagTransport`, with the bare
  `ClassicNetMatch` (no tap) and a `PadBot`. `NetSession.Leave` stops the bots and the host.
- New `godot/Scripts/Net/NetDebugSmoke.cs`: `--smoke-netdebug` (`--smoke-bots N`, `--smoke-seconds S`), see E31.f.

## Notes
- The pack font has no lower-case Latin: `kato_b` is drawn KATO_B (the name itself is lower case).
- The room is an ordinary listen server: another client that knows the port and the random key could join.

## Tests
- `Game.Net.Tests` filter DebugRoomSettings: 4/4.
