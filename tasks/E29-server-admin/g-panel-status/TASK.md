---
id: E29.g
title: "Web panel: status, players and log (read-only)"
status: todo
estimate: 60m
depends: E29.f
scope: src/Game.Server/Admin/Web/; src/Game.Server/Admin/AdminHost.cs; src/Game.Server/Game.Server.csproj; tests/Game.Server.Tests/; tasks/E29-server-admin/g-panel-status/
owner:
assignee: claude
needs:
---

# E29.g Web panel: status, players, log

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`http://127.0.0.1:<admin-port>/` serves a panel embedded in the exe: a token login (kept in `sessionStorage`), a status header
(room, version, protocol, gameplay hash, packs/mods, uptime, phase, match clock and score), the players table (name, IP, number,
side/position, captain/host marks, health, RTT, kept slots with time left) and a live log with a filter. RU/EN switch.

## Context
Plain HTML/JS/CSS as embedded resources (no Node, no bundler, no CDN: the panel must work offline through the tunnel). Live data
from `GET /api/events` (SSE). Actions come in E29.h.

## Read first
- `docs/ADMIN.md` (pages, JSON); `src/Game.Server/Admin/` (AdminHost from E29.e).

## Steps
1. `Admin/Web/index.html`, `app.js`, `style.css`, `i18n.js` (RU/EN strings) as `EmbeddedResource`; served with correct content
   types and `Cache-Control: no-store`; a strict `Content-Security-Policy` (self only).
2. The token is sent as a bearer header from JS (SSE through `fetch` streaming, since EventSource cannot set headers).
3. Health and phase names readable (the game's terms: Комната, Выбор команд, Раздевалка, Матч, Итог).
4. Test: the root returns the page and the resources without a token; the API still needs it.

## Do not
- No external scripts, fonts or images; no player IPs outside the authenticated API.

## Verify
`python scripts/task.py test Game.Server.Tests "AdminWeb"`; manual: a local host + two clients (`--smoke-netplay` or bots), open the
panel in a browser and see the players and log change.

## Done when
- [ ] Panel shows live status/players/log; screenshot in `NOTES.md`; committed with `E29.g: …`.
