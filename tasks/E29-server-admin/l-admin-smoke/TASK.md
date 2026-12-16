---
id: E29.l
title: "Smoke: a server with bot clients driven through the admin CLI"
status: done
estimate: 45m
depends: E29.h, E29.j
scope: scripts/Smoke-Admin.ps1; tests/Game.Server.Tests/AdminSmoke*; tests/Game.Server.Tests/Admin/AdminSmoke*; tests/Game.Server.Tests/Game.Server.Tests.csproj; tasks/E29-server-admin/l-admin-smoke/
owner:
assignee: claude
needs: rom
---

# E29.l Admin smoke

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
One command checks the admin path end to end: start `host` with an admin port, two `LobbyPilot` bot clients walk to a match, the
CLI reads `status`/`players`, sends `say`, `kick`s one bot (it gets Reject(Kicked), the AI takes its position), changes a setting
after `abort`, and `shutdown 5` stops the server with the countdown notices seen by the remaining bot.

## Context
Uses the real pack (needs the local classic pack/ROM). Short run (developer 2026-12-02: short tests).

## Read first
- `docs/ADMIN.md`; `LobbyPilot.cs`; `ProbeCommand.cs`; the netplay smoke in `godot/Scripts/Net/NetSmoke.cs` (for the pattern).

## Steps
1. A test (skippable without the pack) or a PowerShell script; prefer the in-process test with a real UDP port.
2. Assertions on CLI exit codes and the bots' received messages.

## Do not
- No long matches: under 60 s in total.

## Verify
`python scripts/task.py test Game.Server.Tests "AdminSmoke"`.

## Done when
- [ ] Smoke passes; `NOTES.md` with the output; committed with `E29.l: …`.
