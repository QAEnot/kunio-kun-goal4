---
id: E29.a
title: Admin API design: docs/ADMIN.md
status: todo
estimate: 45m
depends:
scope: docs/ADMIN.md; docs/NETPLAY.md; tasks/E29-server-admin/
owner:
assignee: claude
needs:
---

# E29.a Admin API design

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`docs/ADMIN.md` specifies the admin API of the dedicated server so that E29.b-l can be built without further design: endpoints
and JSON, auth, threading, audit, the CLI commands, the panel's pages. NETPLAY.md §11 links to it.

## Context
The developer chose a web panel + CLI with access through an SSH tunnel (E29 GROUP.md "Architecture"). The working assumptions of
GROUP.md (one room, notices without chat, persistent bans, live config) go into the doc as rules; if the developer corrects one,
apply it to the doc and to the affected cards of this epic.

## Read first
- `tasks/E29-server-admin/GROUP.md`, `CONTEXT.md`.
- `docs/NETPLAY.md` §5, §8, §10, §11; `src/Game.Server/HostCommand.cs`, `HostOptions.cs`; `src/Game.Net/Server/ServerCore.cs` (public API).

## Steps
1. Options: `--admin-port <n>` (off when absent; suggested 7780), `--admin-token-file <file>` (required with the port; if the
   file is missing the server creates it with a random 32-byte token, base64url, owner-only permissions, and logs only the path),
   `--admin-bind <addr>` (default 127.0.0.1; any non-loopback value logs a warning; the Docker image uses 0.0.0.0).
2. Endpoints (JSON, `Authorization: Bearer <token>`), at least: `GET /api/status`, `GET /api/players`, `GET /api/log?after=<seq>`,
   `GET /api/events` (SSE: `snapshot`, `log`), `POST /api/players/{id}/kick|host|captain|to-list`, `POST /api/slots/{n}/free`,
   `GET/POST/DELETE /api/bans`, `PUT /api/room/settings`, `POST /api/room/reset-draft|force-start|abort-match|release-pause|end-break`,
   `PUT /api/room` (name, locked, maxPlayers), `POST /api/room/key`, `GET/PUT /api/allowlist`, `POST /api/notice`,
   `POST /api/shutdown {seconds}`, `POST /api/room/restart`. Errors: `{ "error": code, "message": text }` with HTTP 400/401/404/409/429.
3. The snapshot's fields (status, players, match) and which ones are admin-only (IP).
4. Threading: request queue drained by the host loop, results with a timeout; snapshot publication; log ring buffer (2000 lines,
   sequence numbers).
5. Which actions are allowed in which lobby phase (match changes only through commands, settings only in the Room, etc.).
6. CLI: `admin [--port n] [--token-file f] <command> [args]`, commands mirroring the endpoints, `--json` output, exit codes.
7. HTTP stack: compare ASP.NET Core minimal API (Kestrel) and `HttpListener` for SSE support on Linux/Windows and the size of the
   self-contained single-file exe (measure both with `dotnet publish -r linux-x64`); pick one, record the numbers.

## Do not
- Do not write code (a size measurement in a scratch folder is fine, not committed).
- Do not change the protocol here (E29.i does the notice message).

## Verify
`python scripts/tasks.py --check` passes; the doc covers every leaf's needs (re-read cards b-l against it).

## Done when
- [ ] `docs/ADMIN.md` written; NETPLAY.md §11 links it; affected cards adjusted to the doc.
- [ ] `NOTES.md` (choices, measured exe sizes, open points); `status: done`, committed with `E29.a: …`.
