---
id: E4.10
title: Pad 3 Select freeze (07:CEA0) hangs Core forever; make it a multi-step freeze
status: done
estimate: 60m
depends: E4.9
scope: src/Game.Core/ClassicPadPoll.cs; src/Game.Core/ClassicMatch.cs; src/Game.Server/ServerPlay.cs; tests/Game.Core.Tests/Start/MainLoopOracle.cs; tests/Game.Presentation.Tests/FourPadRandomTests.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Presentation/ClassicPresentation.cs; tests/Game.Core.Tests/ClassicPadPollTests.cs; tests/Game.Core.Tests/Start/Pad3FreezeTests.cs; research/RESEARCH_LOG.md; tasks/E4-client/E4.10-pad3-freeze/
owner:
assignee: claude
needs: rom
---

# E4.10 Pad 3 Select freeze hangs Core

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A new Select press on pad 3 freezes the game as on the console (one frame per step, NMIs and sound go on), and a
second pad 3 Select press resumes it. No input can make `ClassicMatchStep.Run` loop forever.

## Context
Found in E4.9 (2026-11-25) with random 4-pad input from power-on: the presentation hung inside step 14 on the title
screen with pads `C1 CE 00 00` after `pads[2] = 6B`. 6B has the Select bit (0x20).

07:CEA0 is ported literally in `ClassicPadPoll.DebugFreeze`. With `$0A` bit 5 set (a new pad 3 Select press), the
ROM waits for the NMI (`$51` change) and re-polls the pads (07:EDCD) once per frame, until another pad 3 Select
press. Core calls `host.ReadPads` in a loop within one step. Every host returns the same pads for the whole step, so
the loop never ends.

Who is affected:
- **The client:** a third joypad, or pad 3 rebound to keys. Select on pad 3 hangs the window for good.
- **The server (E5):** a remote pad 3 would hang the authoritative simulation. Must be fixed before E5.f.

## Read first
- `src/Game.Core/ClassicPadPoll.cs` `DebugFreeze`; `src/Game.Core/ClassicMatchStep.cs` line ~56 (call site, before
  the step's own poll); `tests/Game.Core.Tests/ClassicPadPollTests.cs`.
- ROM: `python research/tools/asm.py list 07 CEA0` (CEA0..CEBC).
- `tests/Game.Core.Tests/Start/MainLoopOracle.cs`: the step oracle. It feeds pads 1 and 2 only ($4016/$4017 bit 0), so
  it never reached this path.

## Steps
1. Decide how a frozen step yields. One option:
   - each `Run` while frozen is one loop pass: one frame, the NMI, then a poll with this step's pads;
   - the step returns unless the poll saw a new Select press;
   - the "frozen" condition must be recoverable from the 2 KiB state (rollback snapshots are RAM only).

   Find what in RAM marks it; if nothing does, document the extra state and how `SaveState` carries it.
2. Oracle: extend the step oracle (or a dedicated test) to feed pad 3 through $4016/$4017 bit 1. Compare RAM after
   each frame of a freeze → resume sequence with the ROM.
3. Regression: 4-pad random input (all bits) from power-on for 2000 steps never hangs (test with a timeout).

## Do not
- Do not filter pad 3 Select in the client or server as the fix (the freeze is the original's behaviour).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```
Expected: all pass, including the freeze oracle and the 4-pad random run.

## Done when
- [x] Freeze and resume match the ROM frame by frame; no input hangs a step.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E4.10: …`.
