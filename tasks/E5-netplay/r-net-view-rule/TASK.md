---
id: E5.r
title: The network match plays under the room's view rule (wide screen in netplay)
status: todo
estimate: 30m
depends: E5.m
scope: src/Game.Net/; godot/Scripts/Net/; tests/Game.Net.Tests/; docs/NETPLAY.md; tasks/E5-netplay/r-net-view-rule/
owner:
assignee: claude
needs: 
---

# E5.r The network match plays under the room's view rule (wide screen in netplay)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E5-netplay/` context.

## Goal
A network match uses `MatchConfig.ViewRule` (Wide by default) on the server and on every client, so netplay shows the wide
field and the new HUD as an offline match does.

## Context
The developer (2026-12-09, testing on a VDS): only the classic picture in netplay, no wide screen. `ClassicNetMatch.Create`
never set `ClassicMatch.ViewRule`, so the shared match ran under Classic and the client's picture took Classic from the snapshot.

## Steps
1. `ClassicNetMatch.Create` sets the match's view rule from the config.
2. Game version raised so an old server and a new client do not meet (their matches would differ).
3. Test; netplay smoke shows the wide picture.

## Done when
- [ ] Netplay matches are wide; tests and the netplay smoke pass.
- [ ] `NOTES.md` written.
- [ ] `status: done`, owner cleared, committed with `E5.r: …`.
