# E34.a Experimental Mednafen rooms

## Files and design

- Game.Net/Transport/MednafenWire.cs, MednafenSession.cs and MednafenTransport.cs implement the TCP adapter.
  Server/ServerThread.cs accepts it as an alternative to LiteNetTransport. A bounded local endpoint
  connects the host player to ServerCore on its normal background thread. One TCP connection per machine
  suffices, including the host. Game.Net/Client/NetConfigs.cs and FieldPaste.cs cover profiles and paste.
- Godot JoinMenuScreen, JoinScreen, NetSession and LobbyScreen, plus the two data/text locales.
  The connection row uses the current menu, sound, marker and pack font. Switching to Mednafen suggests 4046,
  retains custom ports, adds a transient server password, and leaves the room key in the normal profile.
  Reconnect uses the saved transport and the in-memory password and token. No mod or update transfers over the relay.
- Game.Net.Tests/Transport/MednafenTests.cs and Client/NetConfigsTests.cs. Player guide in docs/MEDNAFEN.ru.md.
- New card and group created directly in a fresh task/E34.a worktree for the developer's direct request.
  E33.a was already occupied. No changes were made to that worktree.

## Confirmed

The [0.5.2 release](https://mednafen.github.io/releases/) server source, mednafen-server.cpp, lines 483–512,
893–1040, 1531–1658 and 1917–1969, defines the v3 login, application checks, forwarding, controller layout and
clock. The relay accepts a private game ID and application name. It forwards LOADSTATE to every participant.
One dummy four-byte port and zero local controllers keep the framing constant. The adapter sends the game's
ordered messages through these opaque payloads to retain input step numbers. The previous controller-only
experiment showed that a press and release between two samples can be lost. The host still validates every input.

The v1 adapter uses a room-specific HMAC game ID and ephemeral P-256 public keys in authenticated nicknames.
Each host/guest pair derives its own AES-GCM key. A routing ID, direction, channel and sequenced nonce bind each
packet. This protects reconnect tokens from passive disclosure to other participants. The legacy optional
server password follows Mednafen's MD5 login independently. Use a high-entropy room key and a trusted server.
All room members know the shared secret. Host identity is not pinned. No independent security audit.
Per-peer encryption intentionally keeps the separate copies of Confirmed. The earlier unprotected group
optimization does not apply to this build.

## Verification

- A loopback-only WinSock and timer port of the official 0.5.2 source ran separately with unchanged protocol logic.
  Archive SHA-256 b899b168c5be6f275f017abc5c33a2a0ca0138b52c8b9393d93a5b6e8b6ca776. No upstream files in git.
- With KUNIO_MEDNAFEN_TEST_PORT=4046, Game.Net.Tests filtered to Mednafen, NetConfigs, FieldPaste, ServerThread,
  LiteNetTransport and NetClientTests passed 49/49. The opt-in real-server test includes duplicate hosting, 12 clients
  through draft and match, a late spectator, then a dropped player reconnecting as human 5 with a rotated token.
  Confirmed hashes matched through step 139 with no resync requests. Scripted sockets cover fragmentation,
  oversized frames, missing host, password encoding, tamper, replay, privacy and departure.
- Godot Test-GodotClient.ps1 -Netplay -Shots captured the native menu in Mednafen mode, visually checked at 256x224.
  The standard UDP smoke passed 107 hash checks including the half break. A separate local Windows export passed
  its headless pack smoke. Its test folder, screenshot and client-only zip are outside git in artifacts/mednafen-preview.

## Limits and follow-up

Only local tests so far. The project tests use the real Game.Net/ServerCore via Mednafen, the Godot match smoke
uses UDP. No mixed play with emulators, host migration, file transfer through the relay or dedicated-server
command line for Mednafen. Test with the target operator's permission over a real WAN, especially TCP stalls,
traffic limits and behavior of nonstandard servers. Losing the authority closes the room.

## Done

- [x] Local 6v6, spectator and reconnect passed.
- [x] Profiles, native menu, tests and guide complete.
