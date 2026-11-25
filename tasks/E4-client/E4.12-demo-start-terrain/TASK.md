---
id: E4.12
title: Start during the attract demo stops Core (terrain pointer into PPU registers on screen 01/0A)
status: done
estimate: 60m
depends: E4.10, E4.11
scope: src/Game.Core/ClassicTerrain.cs; tests/Nes.Oracle/NesBus.cs; tests/Nes.Oracle/SubroutineRunner.cs; tests/Game.Core.Tests/Start/MainLoopOracle.cs; tests/Game.Core.Tests/ClassicShotTests.cs; tests/Game.Core.Tests/ClassicBallRollTests.cs; tests/Game.Presentation.Tests/FourPadRandomTests.cs; tests/Game.Core.Tests/Start/DemoStartTests.cs; research/mesen/demo_start.lua; research/RESEARCH_LOG.md; tasks/E4-client/E4.12-demo-start-terrain/
owner:
assignee: claude
needs: rom
---

# E4.12 Start during the attract demo stops Core

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Pressing Start during the attract demo (title → story → demo match) returns to the title without "Core stopped",
with the same RAM as the ROM.

## Context
Found in E4.11 (2026-11-25) with power-on, neutral title, autoplay pads (seed 12345) and Start pressed in the demo
match ($57 = 1, screen 00/02) at step 1625:
- the game goes 00/02 → 01/08 → 01/09 → 01/0A;
- at step 1694 on 01/0A an object still runs its air movement, and its terrain pointer addresses I/O;
- Core throws `NotSupportedException: Terrain pointer addresses unmodelled I/O/PRG RAM`
  (`ClassicTerrain.Read`, from `ClassicAirMovement.Flight` → `ClassicTerrain.Land`);
- the ROM oracle (`MainLoopOracle`) reaches the same state: Core equal to the ROM up to then, then an "unknown read
  Ppu" in the ROM.

So the original game does read a PPU register there. On the console the read returns the PPU open bus or the
status, and the game goes on. A player reaches this with one natural press: Start on the demo.

## Read first
- `src/Game.Core/ClassicTerrain.cs` around line 127 (`Read`), and which pointer/bank it builds.
- `tests/Game.Core.Tests/Start/MainLoopOracle.cs`. The reproduction is the pad generator of `AutoPads` (Godot
  `Scripts/Debug/AutoPads.cs`, seed 12345, a new pair every 6 steps) from zero RAM, plus Start in 00/02 when
  step % 13 == 0.

## Steps
1. Reproduce in a test with the oracle. Record the address read, and whether the value read can change the RAM
   (terrain height, landing) or is masked away.
2. Mesen: the same input from power-on (`research/mesen/start_capture.lua` style). Read what the CPU gets from that
   address at that moment (PPU open bus/status) and the RAM after the step.
3. Model the read with that evidence. If the value does not matter, document it and return a fixed value. If it
   does, model the PPU open bus (last value written to a PPU register) or the status read.
4. Regression: the reproduction runs to the title without an exception and matches the ROM.

## Do not
- Do not swallow the exception in the client.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```
Expected: `DemoStartTests` runs the reproduction to the title against the ROM oracle; all pass.

## Done when
- [x] Start on the demo returns to the title in Core, equal to the ROM; evidence from Mesen in `NOTES.md`.
- [x] `status: done`, owner cleared, committed with `E4.12: …`.
