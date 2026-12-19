# E34.c Single-action Mednafen entry and succession

## Files

- Game.Net/Transport/MednafenRoom.cs, MednafenSuccession.cs, MednafenTransport.cs and MednafenSession.cs.
- Game.Net/Auth, Messages/HandshakeMessages.cs, Client/NetClient.cs and Rollback/RollbackSession.cs.
- Game.Net/Server/ServerCore.cs, ServerThread.cs, StepClock.cs and Lobby/Lobby.cs.
- Godot JoinMenuScreen, JoinScreen, LobbyScreen, NetSession, English and Russian text, docs/MEDNAFEN.ru.md.
- Tests in Game.Net.Tests/Transport/MednafenTests.cs. Card opened in an isolated worktree on the developer's direct request.

## Confirmed

Play tries the guest login. Only a roster without a native host permits creation. Mednafen-Server
0.5.2 SendPlayerList walks slots. YOUJOINED can precede PLAYERJOINED after slot reuse. An echo
after YOUJOINED gives us an ordered roster boundary before declaring a host absent or opening a room.
Competing creators retry guest login with jitter up to four times. Early guest Hellos wait for the local
captain's admission. Watch and reconnect never create. A refused login does not trigger a retry as host.

The new Hello extension advertises a fresh public identity for possible future hosting. Only an
automatic listen server sends succession plans. The next eligible player has the lowest player id
among matching remote players with this feature, requiring a human slot in a match. Each client
receives the nominated public identity on its authenticated channel. Only the nominee gets the
surviving connections' public names, human numbers and AI controller assignments. No session tokens
are sent. The old host's relay departure triggers promotion. The new host opens a fresh socket and
the other guests keep their TCP connections and authenticate to the advertised host. The server
issues new tokens. Clients never elect a host solely on an application timeout.

The new authority loads the confirmed state, discards unconfirmed local predictions, starts the
clock at the original step and sends a fresh State before Start. It waits for the returning seats
up to the handshake timeout. The remaining humans keep their numbers, the previous host's position
uses the existing absent-player behavior. No ROM changes or gameplay formula changes.

## Checks

- Loopback Mednafen-Server 0.5.2 as in E34.a. All nine Mednafen cases passed. Simultaneous entry
  by three players, a spectator, unannounced loss, graceful exit and a second succession. Compared
  restored hashes at the exact confirmed step and later hashes across clients. No desync requests.
  Reproduced a false absent error in repeated lobby transfers. After the roster fix 30 transfers passed.
  Five consecutive automatic test runs passed after correcting captain order. Also passed behind a delayed TCP proxy.
- Checked empty-room spectator behavior, refusal, migration in a lobby and a new join after migration.
  A separate classic match fixture with BCD 3 and 2 at the score bytes documented in ClassicNetMatch.Clock
  verified clock, score and hash after a predicted step was discarded. Existing 6v6 and reconnect test passed.
- Godot netplay smoke matched 126 hashes, including the break. Visually inspected the Mednafen menu.
  Windows export passed its pack smoke. Its network DLL joined two clients in both an automatic room
  and a room hosted by the unmodified 0.4.0 dedicated executable. Local artifacts in artifacts/mednafen-auto.
  The client zip passed CRC verification and excludes the classic pack.
- Used the exported network DLL and classic content for two short two-client lobby checks on
  gs.emu-land.net:4046 at the developer's request. Both joined automatically. Exiting as soon as the
  second nickname appeared was too early to transfer. Waiting for matching PeerInfo and the second
  captain succeeded, including a new reconnect token. Both test sessions disconnected.

## Limits and follow-up

Use updated players for migration. Older clients can join but cannot take part in succession.
Only connected players can reclaim seats across a change. Pre-kickoff draft choices reset, break
votes reset and the referee's partial report is not transferred. Losing the relay, losing both the
authority and its nominated replacement, or a room with only spectators can end the session.
A silent link may have to wait for the relay's idle timeout. No Internet mid-match migration or long-running
congestion test. Next exercise WAN disconnections around halftime and a full 6v6 handoff.
