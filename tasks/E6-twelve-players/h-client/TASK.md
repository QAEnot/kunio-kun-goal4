---
id: E6.h
title: Client: extended line-ups with local pads; markers for every human
status: todo
estimate: 60m
depends: E6.d
scope: godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Input/; src/Game.Presentation/Modern/HumanMarkers.cs; tests/Game.Presentation.Tests/HumanMarkerTests.cs; tasks/E6-twelve-players/h-client/
owner:
assignee: claude
needs: rom, user
---

# E6.h Client: extended line-ups with local pads; markers for every human

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
The Godot client starts extended line-ups chosen in the menus with up to 4 local pads (pad k → human number) and draws a number marker over every human-controlled footballer.

## Context
Developer 2026-12-08: local play up to 4 pads, more humans only over the network. Open item from E14: the marker shows the pad number, not the human number.

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- §3.7.
- `godot/Scripts/Loop/MatchRunner.cs` and `godot/Scripts/Input/PadReader.cs` (how 4 pad bytes reach `ClassicMatch.Step`; find where the E14 marker number is drawn), `ClassicMarkers.cs`.

## Steps
1. Map local pads to human numbers from the menu's line-up; send 12 bytes (absent humans 0) when extended.
2. Presentation: markers from `HumanControl` (object, human number) for all humans; the RAM markers stay for the resident slots.
3. Test the marker list in `Game.Presentation.Tests`; manual check in the client (developer).

## Do not
- Do not edit files outside `scope:`.
- Do not add more than 4 local pads.
- Rebuild `godot/Kunio.Client.csproj` in the main checkout after the merge.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~HumanMarkerTests"
```
Expected: all pass; the developer checks a 2 v 2 with humans on positions 2/4.

## Done when
- [ ] Verify passes; classic tests named there unchanged.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E6.h: …`.
