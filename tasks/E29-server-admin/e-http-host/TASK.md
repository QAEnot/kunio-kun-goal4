---
id: E29.e
title: "Game.Server: HTTP admin host on loopback"
status: todo
estimate: 60m
depends: E29.b
scope: src/Game.Server/Admin/; src/Game.Server/HostCommand.cs; src/Game.Server/HostOptions.cs; src/Game.Server/Game.Server.csproj; tests/Game.Server.Tests/; Kunio.sln; tasks/E29-server-admin/e-http-host/
owner:
assignee: claude
needs:
---

# E29.e HTTP admin host

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`host --admin-port N --admin-token-file F` serves the read endpoints of docs/ADMIN.md (status, players, log, SSE events) on the
loopback address with bearer-token auth, and the request queue that later leaves fill with actions.

## Context
HTTP stack as chosen in E29.a. The host loop (HostCommand) owns ServerCore; the HTTP threads only read published snapshots and
enqueue requests.

## Read first
- `docs/ADMIN.md`; `HostCommand.cs` (loop, ServerLog, OpenRoom), `HostOptions.cs`; `Auth/AttemptLimiter.cs`.

## Steps
1. Options `admin-port`, `admin-token-file`, `admin-bind` in `HostOptions` (also as config lines) and in `Usage`.
2. Token file: read, or create with a random token (owner-only permissions on Linux) and log only its path.
3. `AdminHost` on ASP.NET Core minimal API (Kestrel, `CreateSlimBuilder`; docs/ADMIN.md §10, limits there): bind check
   (loopback unless `--admin-bind`, with a warning), `Host` header check (421), bearer auth with `FixedTimeEquals`,
   `AttemptLimiter(10, 60 000)` per address, 401/429, `Cache-Control: no-store`.
4. `AdminQueue` drained in the loop after `core.Tick()`; snapshot published every 250 ms and after any action; the log ring buffer
   fed from `ServerLog`. A room re-open (new ServerCore) keeps the admin host.
5. `tests/Game.Server.Tests` (xUnit, added to `Kunio.sln`): options parsing, token creation, 401 without token, status/players JSON
   against a host with an in-memory or loopback room, SSE delivers a snapshot.

## Do not
- Do not return the room key or the token in any response or log line.
- Do not touch ServerCore from HTTP threads.

## Verify
`python scripts/task.py test Game.Server.Tests "Admin"`; manual: `curl -H "Authorization: Bearer …" 127.0.0.1:7780/api/status`.

## Done when
- [ ] Read API and tests pass; `NOTES.md` (exe size before/after); committed with `E29.e: …`.
