---
id: E29.h
title: "Web panel: actions with confirmations"
status: done
estimate: 60m
depends: E29.g, E29.i
scope: src/Game.Server/Admin/Web/; tests/Game.Server.Tests/Admin/AdminWebTests.cs; tasks/E29-server-admin/h-panel-actions/
owner:
assignee: claude
needs:
---

# E29.h Web panel: actions

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
The panel's controls for every action endpoint: per player (kick with a reason, ban, host, captain, to the list, free a kept slot),
lobby and match (settings form, reset draft, force start, abort match, release pause, end break), server (room name, lock, max
players, key rotation, allowlist editor, bans list), notice to all, shutdown and room restart with a countdown.

## Context
Destructive actions (kick, ban, abort, shutdown, key rotation) ask for a confirmation; buttons not allowed in the current phase are
disabled with a tooltip giving the reason (docs/ADMIN.md §5); an API error is shown as a message, not lost.

## Read first
- `docs/ADMIN.md`; the panel of E29.g.

## Steps
1. Player row menu, lobby/match block, server block, bans and allowlist pages.
2. Settings form with the fields and limits of the Room's match settings (half 120-600 s, overtime 30-600 s, bots, weather, view,
   super shots).
3. RU/EN strings for every control.

## Do not
- No server-side changes (handoff to E29.f/i if an endpoint is missing).

## Verify
Manual with a local host and bot clients: each action once, its effect in the panel and in a client; screenshots in `NOTES.md`.

## Done when
- [ ] Every endpoint has a control; `NOTES.md` with the check list; committed with `E29.h: …`.
