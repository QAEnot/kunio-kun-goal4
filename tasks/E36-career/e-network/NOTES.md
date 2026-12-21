# E36.e Shared network career

The developer requested six players playing through a single campaign together on 2026-12-21.
This was a new direct assignment without an existing card. The worktree, private links and claim were
created manually in the order used by task.py start. The main checkout was kept for integration.

## Implementation and decisions

- [x] Game.Core/Flow/ClassicCareer.RecordResult shares the existing result and bracket code with offline save replay.
  No simulation, local career flow, player count checks or offline save format changes.
- [x] Game.Net/Lobby/CoopCareer, ConfigEdit and Lobby, ServerOptions and ServerCore handle one Japan side,
  automatic seating of eligible players, the captain's draft and locker, server-only scoring and the next fixture.
  The six Japan 1 characters face the existing AI teams. One to six peers can play, including the keeper.
  The host can cycle qualifying rivals. A seventh player waits in the list. The captain can move or replace a player.
  Minibattle time, bot speed, weather and skill settings carry over. The campaign fixes teams, penalties after regulation,
  no overtime, one controller per seat and automatic entry to the cup at qualification.
- [x] Messages/CareerState, LobbyMessages, MessageType, HandshakeMessages and FrozenFloorTests cover protocol 12.
  Clients and server must upgrade together. See docs/NETPLAY.md section 5 for wire layout and checkpoint paths.
  The server alone can submit history for replay on host migration. MenuEdit 8 takes one validated action byte.
- [x] HostCommand and NetSession persist the latest season in one host-local slot. A finished season is replaced
  on the first result of the next season. No mid-match checkpoint. Client-hosted relay and debug rooms keep
  progress during the session only. A damaged file is never overwritten. On a write error the next completed
  game retries the whole history.
- [x] LobbyScreen, NetDraftView, DraftScreen, NetSession.Debug and data/text/{ru,en}.json cover entry via
  the draft button or Select, opponent preview, totals, result and continue/exit. The host chooses settings
  before entering. The captain selects Ready and then Play. Offline talks, gifts, the second Japan roster
  and phone calls are outside this network adaptation.

## Evidence

- CoopCareerTests drive six authenticated memory peers, a reserve and a spectator. A complete ClassicNetMatch
  uses six PadBots and a held half break, confirms a final score on all six peers, then replays all inputs and
  commands with the same final hash. Other cases cover unauthorised edits, a retry, a host handoff snapshot,
  repeated checkpoint reloads through championship, cup loss and missing qualification.
- Game.Net.Tests filtered run passed 153 with three opt-in relay tests skipped. Game.Core.Tests ClassicCareer
  passed 19. Game.Content.Tests Strings and Font passed 16. Game.Server.Tests AdminHostTests and MednafenHostTests
  passed nine with one opt-in relay test skipped. Running the local loopback-only Mednafen 0.5.2 fixture
  and setting KUNIO_MEDNAFEN_TEST_PORT=4046 enabled all four. MednafenTests passed 9/9 and MednafenHostTests
  passed 2/2 on rerun. In total 201 distinct filtered tests passed.
- Godot headless pack smoke passed. NetDebugSmoke with --smoke-netdebug --smoke-coop --smoke-seconds 10
  entered the career and started the match over loopback UDP with five remote pad bots and one host bot.
  With 120 ms simulated ping, 20 ms jitter and 5-6% loss the two runs compared 42 and 38 confirmed hashes
  across the six clients with zero mismatches or resync requests. The second run used Select. The draft
  screenshot was inspected locally at artifacts/E36.e/coop-draft.png. No extracted assets are committed.

## Handoff

No new gameplay formula or ROM hypothesis. The next useful check is a six-person WAN playtest including a
keeper disconnect, a substitute in the next draft and returning to the same host's checkpoint.
