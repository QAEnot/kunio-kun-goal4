# E5.e notes: lobby state machine

## Files
- `src/Game.Net/Lobby/Lobby.cs` (namespace `Kunio.Game.Net.Lobbies`): players, 12 human numbers, ready flags, captains (from the
  `MatchConfig` line-ups), phase, `MatchConfig`, `Series`, host. `Join`, `Leave`, `SetHost`, `SetPeerInfo`, `Apply(LobbyRequest)`,
  `Edit(MenuEdit)`, `CanStart`, `FinishMatch`, `State` (a `LobbyState`, rebuilt with `Revision` + 1 on every change), `Kicked`.
- `src/Game.Net/Lobby/ConfigEdit.cs`: copies of `MatchConfig` with settings, humans, teams, a line-up or a captain replaced.
- `src/Game.Net/Messages/MessageType.cs`, `LobbyMessages.cs`: `LobbyAction.StartMatch = 7` (host, Tactics).
- `tests/Game.Net.Tests/Lobby/LobbyTests.cs` (15 tests); `MessageCodecTests`: action 8 is now the first invalid one.
- `docs/NETPLAY.md` §3 (LobbyRequest actions), §5 "Lobby rules" (rules, phase changes, MenuEdit payloads).

## Decisions
- **Followed NETPLAY.md (revised by E5.o), not the card's text:** the card still spoke of "4 pads" assigned by the host; §5/§12 now
  have human numbers 1-12, phases, captains, MenuEdit validation and the series. The card's rules map as: mismatched hash cannot
  take a number; one number per player; start needs every taken number ready.
- **Dense numbers.** `MatchConfig` line-ups expect team t's humans to be exactly 2i + 1 + t for i < count, so the lobby keeps them
  dense: a request for number n means "team of n's parity, lowest free number"; leaving (Room) shifts the team's higher numbers down.
  Other players' numbers may change in the Room; nothing is lost because line-ups are only edited in Tactics.
- **New action 7 StartMatch** (host): §5 said "when the host asks in phase 2" without a message for it.
- **Automatic phase changes** on "everybody ready" (Room → Team select, Team select → Tactics); only the match start needs the host.
- **Team select order** as the T358 screen (developer 2026-12-01): captain 1 picks, readies, then captain 2. A captain cannot ready
  without a pick. A side without humans is decided by the host.
- **Consent (Cfg bit 5 off):** a line-up edit may not change the position of any other human; the captain may move itself and
  change characters/formation, and may hand over the captaincy (§5 "or by the captain in Tactics").
- **Leaving:** in Team select/Tactics the lobby returns to the Room (a line-up with a missing human is invalid); in Match/Result the
  number stays reserved and empty (E5.k gives it back on reconnect); "next game" with an empty number goes to the Room.
- **Colours (MenuEdit 3) refused** with "kits travel with E20.e": the kit colours are presentation, not in `MatchConfig`; E20.e
  defines their payload.
- `ConfigEdit` duplicates the client's `MatchConfigs` (godot/Scripts/Ui/Screens), which is engine-free but lives in the client.

## Verification
- `dotnet test tests/Game.Net.Tests -c Release --filter "Lobb|Messages|Auth|Transport"`: 73/73 (15 lobby, 41 messages, 9 auth, 8 transport).
  Lobby tests: `MismatchedHashCannotTakeANumber`, `OneNumberPerPlayerAndNumbersAreDense`, `TeamOfSixIsFull`,
  `ReadyMovesTheRoomToTeamSelect`, `TeamSelectGoesCaptainZeroThenCaptainOne`, `TheHostDecidesForTheComputerSide`,
  `LineupEditsFollowTheConsentFlag`, `CaptainIsHandedOverByTheHostOrTheCaptain`, `StartNeedsTheHostAndEverybodyReady`,
  `StaleAndUnauthorisedEditsAreRejected`, `KickAndHostHandover`, `LeavingBeforeTheMatchGoesBackToTheRoomDuringItReserves`,
  `AutobanIsDrawnOnceBeforeTheFirstGame` (3 bans), `RevisionIncrements` (+1 per change, 0 per refusal),
  `TwelvePlayersPlayASeries` (12 players + a spectator, 6 v 6, line-up controllers 1 5 7 9 11 3, match, result, next game,
  LobbyState through the codec).
- `dotnet build Kunio.sln -c Release`: 0 warnings.

## Open questions
- LobbyState has no player names (and no "mismatched" mark): clients cannot list who is in the room. Proposal: a `Players` message
  (player id, name, flags) on every join/leave, or names in LobbyState (12 × ≤ 33 B). For E5.f/E5.m.
- Time limits for a silent captain in Team select (§13) are not implemented: the server core (E5.f) owns the clock.
- Move `MatchConfigs`/`ConfigEdit` into Game.Core so the client and the lobby share one helper (small follow-up).

## Handoff
E5.f: one `Lobby` per room; `ServerHandshake.Authenticated` → `Join(playerId, name)`; PeerInfo → `SetPeerInfo`; LobbyRequest/MenuEdit →
`Apply`/`Edit` (log refusals); broadcast `State` when `Revision` changed; on `Phase == Match` build the match from `Config` and send
Start; at the end `FinishMatch(winner)`; `Kicked` → Reject(Kicked) and disconnect.
