---
id: E18.r
title: Halftime scoreboard and tie screen texts as T358 00/08, 00/0C
status: in-progress
estimate: 60m
depends: E18.o, E18.k
scope: godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Debug/FlowPilot.cs; tasks/E18-t358-screens/r-halftime/
owner: claude
assignee: claude
needs: rom
---

# E18.r Halftime scoreboard and tie screen texts as T358 00/08, 00/0C

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The halftime scoreboard shows "HALFTIME" and the tie screen the Latin team names as T358, and E18.b's shots include them.

## Context
E18.c NOTES "Halftime scoreboard". The picture is the original's; only texts differ (check the client first).

## Read first
- Captures `artifacts/t358/screens/match/match-04-0008-m0.png`, `match-16-000C-m3.png`.

## Steps
1. Shoot the client's 00/08 and 00/0C (FlowPilot shot inside MatchRunner).
2. Compare; change texts if they differ.

## Do not
- Do not edit files outside `scope:`.
- Do not commit anything read from a ROM (E8 rule): hack graphics and texts come from the local pack.

## Verify
```
. ./scripts/Use-Godot.ps1; dotnet build godot/Kunio.Client.csproj
./scripts/Test-GodotClient.ps1 -Shots artifacts/client/screens
```
Then compare the new `flow-*` shot of the screen with the T358 capture (or rebuild the pair in `artifacts/e18c/`, E18.c NOTES).
Expected: flow ok; the screen's shot matches the E18.c table (positions within 1-2 px).

## Done when
- [ ] Goal works; `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E18.r: …`.
