# E24.b notes

## Files
- `src/Game.Net/Lobby/Lobby.cs`: the Room is the captains' draft (NETPLAY §5): list (join order), 2 x 6 positions, captains,
  turn, owed picks, selections, draft ready, reset request; `Draft()` after every Room change (captain succession, a side without
  a captain takes the first matching list player, numbers / controllers / captains from the positions); Select, Place (list:
  empty position and turn or owed pick; own team: swap), Return (+1 owed), GiveCaptaincy (own team: captaincy moves; list player:
  swap; outside the Room: own team, captain or host), ResetAsk / ResetAnswer, Ready in the Room = captain's draft ready (allowed
  when no matching player is left in the list or the own team is full; any change of the team clears it). Leaves: Room frees the
  position (captain -> next of the team by join order, else the list's first); Team select / Tactics back to the Room; Match /
  Result keep the number reserved (Reclaim puts the new id back at the number's position). Tactics line-up edits move the draft
  positions too (`PullLineup`).
- `src/Game.Net/Lobby/ConfigEdit.cs`: `People` (humans and both line-ups at once).
- `src/Game.Net/Messages/LobbyMessages.cs`: `LobbyDraft` (21 + n bytes, wire read/write, `Place`), LobbyState carries it last;
  `LobbyRequest(action, a, b)` (args 0..32).
- `src/Game.Net/Messages/MessageType.cs`: `LobbyAction` Select 1, Place 2, Ready 3, NotReady 4, GiveCaptaincy 5, Kick 6,
  StartMatch 7, Return 8, ResetAsk 9, ResetAnswer 10. `Hello.CurrentProtocol` = 3.
- `src/Game.Net/Client/LobbyPilot.cs`: in the Room a captain readies (the first two players are the captains, numbers 1 and 2).
- `src/Game.Net/Client/NetClient.cs`: `Request(action, a, b)`.
- `godot/Scripts/Net/LobbyScreen.cs`: the Take / Leave number buttons removed (the draft screen is E24.c); texts
  `net.take`, `net.leave_slot` are unused now (E24.c removes or reuses them).
- Tests: `LobbyTests` rewritten for the draft (new: captains and numbers from positions, turns, owed pick, ready rules, handover,
  reset, captain leaving the Room); harnesses of `ServerCoreTests`, `BreakVoteTests`, `NetplaySimulationTests` draft in turns
  (simulation spectators join after the draft); `MessageCodecTests` draft round trip, sizes, malformed draft bytes.

## Decisions taken here
- Captains are made when a player's PeerInfo matches (the hash arrives after Join), so "join order" = order of matching PeerInfo
  in practice; a player with a different hash stays in the list and is never captain.
- A side without a captain takes the first matching player of the list at once (Room only), at position 0 or its first empty one.
- The reset puts the captains back at position 0.
- A spectator in the list can only stay if both teams are full when the captains ready (rule of the developer); tests that need
  spectators let them join after the draft.

## Tests
- Game.Net.Tests: 154 passed, 0 failed (whole project, ROM-backed simulations included).
- Client build 0 errors 0 warnings; Game.Server build 0/0.
- Netplay smoke: hashes-equal, kits=picks 0100/0011 clash-held/refused/changed True (the pilots ready as captains).

## Handoff
- E24.c: the draft screen over the Room (LobbyState.Draft; requests Select/Place/Return/GiveCaptaincy/Ready/ResetAsk/Answer).
