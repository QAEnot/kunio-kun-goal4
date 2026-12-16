---
id: E29
title: "Server administration: web panel and CLI over a local admin API"
depends: E5, E24
---

# E29. Server administration: web panel and CLI over a local admin API

Developer, 2026-12-16: «Нужно иметь возможность управлять сервером через веб-интерфейс или же через отдельное приложение.
Функционал должен покрывать серверные возможности, управление лобби, и других параметров сетевой игры.» After the proposal:
«Веб-панель с CLI, доступ через SSH-туннель, заводи карточки E29».

Today the dedicated server (`Kunio.Game.Server host`, NETPLAY.md §11) is managed only by its command line and `server.conf`; the
only live change is the allowlist reload. The host's powers (kick, start, settings) belong to a player in the room (`--admin <name>`,
which orders the room but does not secure it). There is no channel for an operator.

## Architecture (decided)
- **Admin API inside `Kunio.Game.Server`**: HTTP + JSON on its own TCP port, listening on **127.0.0.1 only** (and `::1`). Remote
  access is an SSH tunnel (`ssh -L 7780:127.0.0.1:7780 vds`); no built-in TLS, no public bind. Docker: bind 0.0.0.0 inside the
  container and publish only to the host's loopback (`-p 127.0.0.1:7780:7780`).
- **Auth**: a bearer token from its own file (`--admin-token-file`), never the room key, never logged; failed attempts limited
  (`AttemptLimiter`); every admin action goes to the log as an audit line (`admin: kick 3 'Name'`).
- **Threads**: `ServerCore` stays single-threaded. HTTP handlers put requests into a queue that the host loop drains between ticks
  (each request gets its result back); readers get an immutable snapshot the loop publishes (every 250 ms and after a change) and a
  ring buffer of log lines. Every change to a running match goes through the existing commands (Confirmed), so determinism holds.
- **Web panel**: static HTML/JS/CSS embedded in the exe (no Node, no build step), RU/EN, live updates by SSE.
- **CLI**: `Kunio.Game.Server admin <command>` calls the same HTTP API (for SSH sessions and scripts).
- The listen server (in-client host) keeps its in-game host controls; it gets no admin port in this epic.

## Working assumptions (E29.a writes them into docs/ADMIN.md; the developer may correct them)
- One room per server process, as now (several rooms = a later epic: it changes the handshake).
- Announcements: server → players text only (restart warnings, notices); no player chat in this epic. Protocol bump (E29.i).
- Bans: by IP/CIDR and by name, optional expiry, kept in a file across restarts (`deny.txt`), checked before the handshake.
- Live config: room name, room key rotation (connected players stay), allowlist, max players, "room locked" (no new joins).
  Packs and mods change only by restarting an empty room (they change the gameplay hash). Live changes are kept in an
  `admin-state.json` next to the config; `server.conf` (the operator's file) is never rewritten.

## Leaves
- E29.a design: docs/ADMIN.md (endpoints, JSON, auth, threading, audit, CLI), NETPLAY.md §11 link.
- E29.b Game.Net: admin snapshot (room, phase, players with health/RTT/IP, match clock and score, counters).
- E29.c Game.Net: admin player actions (kick, host, captain, to the list/spectators, free a kept slot).
- E29.d Game.Net: admin room and match actions (settings, reset draft, force start, abort match, pause, end break, lock).
- E29.e Game.Server: the HTTP admin host (options, token, loopback bind, queue, snapshot, SSE) and a server test project.
- E29.f Game.Server: bans and live config (deny.txt, key rotation, name, max players, admin-state.json).
- E29.g web panel: status, players, log (read-only).
- E29.h web panel: actions with confirmations (players, lobby, match, server, shutdown with countdown).
- E29.i announcements: protocol 7 ServerNotice, the client's banner, shutdown countdown notices.
- E29.j CLI `admin` subcommand.
- E29.k deploy: SSH tunnel guide, Docker/systemd, server.conf, release archive.
- E29.l smoke: a server with bot clients driven through the CLI (kick, settings, notice, shutdown).
