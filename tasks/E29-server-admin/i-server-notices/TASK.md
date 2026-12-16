---
id: E29.i
title: "Announcements: protocol 7 ServerNotice, shutdown countdown, client banner"
status: todo
estimate: 60m
depends: E29.d, E29.g, E25.w
scope: src/Game.Net/Messages/; src/Game.Net/Server/ServerCore.cs; src/Game.Net/Client/NetClient.cs; src/Game.Server/Admin/; src/Game.Server/HostCommand.cs; godot/Scripts/Net/; data/text/; docs/NETPLAY.md; tests/Game.Net.Tests/Messages/; tests/Game.Net.Tests/Server/Admin/; tests/Game.Server.Tests/; tasks/E29-server-admin/i-server-notices/
owner:
assignee: claude
needs:
---

# E29.i Announcements

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
The operator's text reaches every player: a new reliable message **ServerNotice** (kind: info / shutdown in N s / room restart in N s,
UTF-8 text ≤ 128 bytes), protocol 7. `POST /api/notice`, `POST /api/shutdown {seconds}` and `POST /api/room/restart {seconds}` send it
(the countdown repeats at 60/30/10/5 s), then stop or restart the room as SIGTERM does today. The client shows a banner over the
lobby and the match for a few seconds (the countdown stays until it ends).

## Context
Protocol 6 → 7 (`Hello.CurrentProtocol`), NETPLAY.md §3 gets the layout. The banner must not cover the score; it does not pause.

## Read first
- `docs/ADMIN.md`; `Messages/MessageType.cs`, `MessageCodec.cs`, `LobbyMessages.cs` (layout style); `NetClient.cs` (dispatch);
  `godot/Scripts/Net/NetSession.cs`, `RoomInfoView.cs`, `NetMatchRunner.cs` (where to draw); `HostCommand.cs` (Shutdown path).

## Steps
1. Message, codec, round-trip test; NETPLAY.md §3 row; protocol 7.
2. ServerCore `Notice(kind, seconds, text)`; HostCommand countdown scheduler on the loop thread.
3. Client: `NetClient.Notice` event; a banner node in the network screens and the match (RU/EN fixed texts for the countdown kinds,
   the operator's text as is).
4. Tests: codec, delivery to all peers including spectators, countdown ends in a shutdown (Leave(ServerShutdown)).

## Do not
- No player chat.

## Verify
`python scripts/task.py test Game.Net.Tests "ServerNotice|Messages"`, `python scripts/task.py test Game.Server.Tests "Admin"`,
the netplay smoke.

## Done when
- [ ] Notice end to end; banner screenshot in `NOTES.md`; committed with `E29.i: …`.
