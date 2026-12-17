---
id: E30.n
title: "Update dialog: stall text and retry label; timeout rule in UPDATES.md"
status: todo
estimate: 15m
depends: E30.m
scope: godot/Scripts/Net/LobbyScreen.cs; docs/UPDATES.md; tasks/E30-updates-spectators/n-stall-dialog/
owner:
needs:
---

# E30.n Update dialog: stall text and retry label; timeout rule in UPDATES.md

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A stalled download shows `net.update.stalled` and the action reads `net.update.retry`; docs/UPDATES.md §4 states the
request timeout rule and the background finish (E30.m).

## Context
E30.m added `UpdateFlow.FailureText(text)` and `GetLabel(text)`; `LobbyScreen.UpdateDialog` still formats
`net.update.failed` with the raw error and always labels the action `net.update.get`.

## Steps
1. `LobbyScreen.cs`: the failed line uses `u.FailureText(text)`, the get action `u.GetLabel(text)`.
2. `docs/UPDATES.md` §4: re-send rule, silent-server probe, 30 s stall, parts kept, background worker, inline default.

## Verify
Client build `godot/Kunio.Client.csproj`: 0 errors; `task.py finish` smoke.

## Done when
- [ ] The dialog uses both helpers; §4 updated.
- [ ] `NOTES.md` written.
- [ ] `status: done`, owner cleared, committed with `E30.n: …`.
