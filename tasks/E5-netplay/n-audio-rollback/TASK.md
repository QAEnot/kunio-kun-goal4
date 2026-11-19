---
id: E5.n
title: Audio under rollback
status: deferred
estimate: 45m
depends: E5.m, E4.6.c
scope: godot/Scripts/Net/AudioRollback.cs; tasks/E5-netplay/n-audio-rollback/
owner:
assignee:
needs:
---

# E5.n Audio under rollback

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2: deferred until M1 is done (the coordinator sets `status: todo` and `assignee:` then).

## Goal
During netplay the synthesizer gets APU writes only from first-time simulated steps; after a rollback its register state is set from the re-simulated present (NETPLAY.md §7, Audio), and the effect is measured.

## Context
Decided in NETPLAY.md: predicted audio for latency, at the cost of rare doubled/missing effects within 200 ms.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §7; the E4.6 audio classes

## Steps
1. Wrap the APU write sink of the netplay runner: pass through on first simulation, swallow during re-simulation, then write the final register shadow.
2. Measure in the E5.i scenario with audio capture: count steps whose APU writes differ between predicted and confirmed runs; write the numbers in NOTES.md.

## Do not
- Do not change Core's sound driver.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the client smoke still passes; measurements are in NOTES.md.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.n: <summary>`.
