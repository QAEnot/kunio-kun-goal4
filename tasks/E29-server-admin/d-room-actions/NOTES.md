# E29.d notes

## Done
- `AdminAction` kinds 6-15: ChangeSettings(MatchConfig), ResetDraft, ForceStart, AbortMatch, NextGame(newSeries), ReleasePause,
  EndBreak, Rename(name), Lock(bool), MaxPlayers(n). Applied ones log `admin: <text>`.
- Lobby (host rule paths, no acting player): `ChangeSettings` (Room; `ConfigEdit.Settings`, the MatchConfig ctor checked the
  ranges), `RestartDraft` (Room; as an agreed reset), `CanForceStart`/`ForceStart` (Tactics, a number taken, no kit clash),
  `NextGame` (Result; the MenuEdit NextGame body moved into `GoOn`, shared), `Rename` (1-32 UTF-8 bytes, not blank, valid text;
  `RoomName` now settable, goes out in the next LobbyState).
- ServerCore: force start uses the StartMatch path (`StartWith`: the match is built first, then the lobby enters Match).
  Abort: as E5.q "everybody gone" without closing the room (`Lobby.AbandonMatch`, pending commands cleared); clients end their
  match on the LobbyState (NetClient). ReleasePause through `Schedule`. EndBreak sets a flag: the next `HoldBreak` ends the
  break even while a team waits ("half break over … (operator)").
- Admission: `ServerHandshake.Admission(name, address) → CloseReason?`, asked on Hello after the version check (refused:
  Reject(reason, "not admitted")). `ServerCore.Admission` (owner's hook, E29.f bans) is asked first, then the lock.
- Lock: new players get Reject(Full) (protocol 7 gives `Locked`, E29.i). Hello carries no token (the Reconnect follows the
  Welcome), so a locked room admits a name that has a dropped session with a kept number; such a player who does not send
  Reconnect just joins as a spectator. Documented in docs/ADMIN.md §6 on main.
- MaxPlayers: `_handshake.MaxPlayers` (ids 1..n for new handshakes; players above stay). Snapshot: `MaxPlayers` and `Locked`.

## Tests
`AdminRoom` 6/6 (FakeMatch harness of ServerCoreTests, no ROM): settings/rename/reset + refusals in the Room; force start,
release pause, abort; next game from the result; end a held break nobody ended; lock, max players, admission hook;
a reconnect into a locked room. With `AdminPlayer|RoomSnapshot|ServerCore|Lobby|Handshake|Reconnect`: 71/71.
