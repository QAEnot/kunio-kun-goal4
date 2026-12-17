---
id: E30.o
title: "Netplay smoke: held break with a dropped player, a room mod the client lacks, the Watch overlay"
status: done
estimate: 60m
depends: E30.l, E30.k
scope: godot/Scripts/Net/NetSmoke.cs; scripts/Test-GodotClient.ps1; tasks/E30-updates-spectators/o-smoke-break-mod/
owner:
needs:
---

# E30.o Netplay smoke: held break with a dropped player, a room mod the client lacks, the Watch overlay

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`--smoke-netplay` also passes through: a held break where a human player has dropped (the waiting screen for the others,
the BreakWait vote while a vote is due, back to the match), a room whose mod one bot lacks (the waiting screen with
«Загрузка модов комнаты» and progress, then the lobby), and the Watch overlay of a floor-only client (RoomInfo).
Each prints an `ok` line and saves a screenshot that is looked at.

## Context
E30.l wired these screens but no smoke reaches the break vote or a mod download (E30.l NOTES.md); E30.k checked the
protocol side in-process only (E30.k NOTES.md, handoff).

## Read first
- `tasks/E30-updates-spectators/l-waiting-wiring/NOTES.md`, `k-smoke/NOTES.md`.
- `godot/Scripts/Net/NetSmoke.cs` (the existing `waiting=ok`, `spectator=ok` steps), `NetWaiting.cs`, `BreakWait.cs`.

## Steps
1. Held break: drop one bot's connection during the first half, reach half time, assert the others' waiting screen with
   the captains' state, vote, resume; line `break=ok`.
2. Room mod: the host enables a mod that one bot's mods folder lacks (a temp mods dir), assert the download screen with
   progress and the lobby after it; line `mod=ok <bytes>`.
3. Floor-only client: a test-only `--smoke-simulation <n>` override (smoke only, never in a release path) to join as
   another simulation version; assert the Watch overlay shows the room and score; line `watch=ok`.
4. Screenshots `e30o-break.png`, `e30o-mod.png`, `e30o-watch.png`; look at them.

## Do not
- Do not edit files outside `scope:`; no production behaviour changes (a real bug: minimal fix, noted).

## Verify
`task.py finish` rebuilds the client and runs the smoke: the new `ok` lines present, the rest unchanged.

## Done when
- [ ] The three steps pass and the screenshots were looked at.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.o: …`.
