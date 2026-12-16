---
id: E29.f
title: "Game.Server: action endpoints, bans and live config"
status: done
estimate: 60m
depends: E29.d, E29.e
scope: src/Game.Server/Admin/; src/Game.Server/HostCommand.cs; src/Game.Server/HostOptions.cs; src/Game.Net/Auth/ServerHandshake.cs; src/Game.Net/Server/ServerCore.cs; docs/ADMIN.md; src/Game.Server/Banlist.cs; src/Game.Server/Allowlist.cs; tests/Game.Server.Tests/; deploy/server.conf; tasks/E29-server-admin/f-bans-live-config/
owner:
assignee: claude
needs:
---

# E29.f Action endpoints, bans and live config

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
The action endpoints of docs/ADMIN.md work through the queue (E29.c/d actions); bans (IP/CIDR or name, optional expiry, reason)
are kept in `deny.txt` and refused before the handshake (IP) or at Auth (name); live config (room name, key rotation, allowlist
edit, max players, lock) is applied and kept in `admin-state.json`, read at start after `server.conf`.

## Context
`server.conf` is the operator's file and is never rewritten. A new key applies to new handshakes; connected players stay.
The room name changes at once (E29.d, LobbyState); this leaf saves it in admin-state.json.

## Read first
- `docs/ADMIN.md`; `Allowlist.cs` (format, reload); `HostCommand.cs` (accept callback, ReadKey, OpenRoom).

## Steps
1. Action endpoints → `AdminAction`s, HTTP codes from the results.
2. `Banlist` (`deny.txt` format of docs/ADMIN.md §1: parse, match, expiry, reload on change, save atomically); the accept
   callback checks IP bans next to the allowlist; the admission hook of E29.d checks name bans, lock and max players; a new ban
   kicks matching connected players at once.
3. Allowlist GET/PUT (validated with `Allowlist.TryLoad` before saving); key rotation writes the key file atomically.
4. `admin-state.json` load/save; precedence: command line > admin-state.json > server.conf (document in docs/ADMIN.md if it differs).
5. Tests: bans (IP, CIDR, name, expiry), allowlist PUT with a bad line refused, key rotation (old key refused, new accepted),
   state file round-trip.

## Do not
- Do not log the key or the token; do not rewrite `server.conf`.

## Verify
`python scripts/task.py test Game.Server.Tests "Admin|Ban"`.

## Done when
- [ ] Endpoints, bans, live config and tests pass; `NOTES.md`; committed with `E29.f: …`.
