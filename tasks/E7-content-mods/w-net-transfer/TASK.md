---
id: E7.w
title: Netplay: mod transfer server to client (mod list, missing files, cache, hash check)
status: todo
estimate: 60m
depends: E7.m
scope: src/Game.Net/; src/Game.Content/Packs/; godot/Scripts/Net/; tests/Game.Net.Tests/; docs/NETPLAY.md; tasks/E7-content-mods/w-net-transfer/
owner:
assignee: claude
needs: rom
---

# E7.w Netplay: mod transfer server to client (mod list, missing files, cache, hash check)

Before you start: read `docs/NETPLAY.md` §3, §5, `docs/CONTENT_PACKS.md` §3.19-§3.20.

## Goal
A client whose gameplay hash differs from the room's gets the server's mod list, downloads the missing mod files in chunks, stores them in a cache folder, reloads its content and joins with the server's hash.

## Context
Developer (2026-12-10): new teams play in netplay; server changes allowed. Mods are small (team JSON and art, ~60 KiB a team).

## Read first
- `src/Game.Net/Lobby/Lobby.cs`, `src/Game.Net/Messages/LobbyMessages.cs`, `src/Game.Server/HostCommand.cs`, `godot/Scripts/Net/NetSession.cs`.

## Steps
1. Messages: ModList (S→C), ModRequest (C→S), ModChunk (S→C). 2. Server: serves its mods' files (sha-checked). 3. Client: cache folder, reload, hash compare. 4. NETPLAY.md.

## Do not
- No ROM data or extracted assets in the repository or in test fixtures.

## Verify
```
python scripts/task.py test Game.Net.Tests "Transfer"
```

## Done when
- [ ] Goal reached; tests pass; `NOTES.md` written.
