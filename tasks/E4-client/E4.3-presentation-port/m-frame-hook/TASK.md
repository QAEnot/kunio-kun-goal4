---
id: E4.3.m
title: Core: per-NMI frame hook for the presentation
status: done
estimate: 45m
depends: 
scope: src/Game.Core/Sound/ClassicNmi.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/Screens/ClassicVramFlush.cs; tests/Game.Core.Tests/FrameHookTests.cs; src/Game.Core/ClassicScreenLoad.cs; src/Game.Core/ClassicHalfTimeMenu.cs; src/Game.Core/Screens/HalfTime/ClassicMenuScreen0D.cs; src/Game.Core/Screens/Results/ClassicResultsScreen.cs; tasks/E4-client/E4.3-presentation-port/m-frame-hook/
owner:
assignee: claude
needs: 
---

# E4.3.m Core: per-NMI frame hook for the presentation

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
Core calls an optional sink once for every NMI the console would execute, in order: the `$05E6` frames after a step and every full-NMI wait inside a step. Without a sink nothing changes.

## Context
Inside a step Core models a full-NMI wait as `ClassicNmi.Frame(ram)` and/or `ClassicVramFlush.Run(ram)` (22 call sites in the half-time menus and the results screen). After a step, `ClassicMatchStep.Run` runs the sound driver `host.Frames(ram)` times. The renderer must see each of these frames with the RAM **before** the NMI's RAM effects (the queues still full).

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Core/Sound/ClassicNmi.cs`
- `src/Game.Core/ClassicMatchStep.cs`
- `src/Game.Core/Screens/ClassicVramFlush.cs`
- `tests/Game.Core.Tests/FrameHookTests.cs`

## Read first
- `src/Game.Core/Sound/ClassicNmi.cs`, `src/Game.Core/ClassicMatchStep.cs` (lines with `Frames` and `ClassicSoundDriver.Update`)
- `grep -rn "ClassicNmi.Frame\|ClassicVramFlush.Run" src/Game.Core` (all call sites)

## Steps
1. In `ClassicNmi.cs` add `public delegate void FrameSink(Span<byte> ram);` (namespace `Kunio.Game.Core`) and a
   `[ThreadStatic] private static FrameSink? s_sink;` set by an overload `Enter(ClassicPrgRom rom, ClassicApu? apu, bool enabled, FrameSink? sink)`
   (the old `Enter` calls it with `null`). `Frame(ram)` calls `s_sink?.Invoke(ram)` **before** the sound driver.
2. `ClassicVramFlush.Run`: call the sink first (through a new `internal static void ClassicNmi.Notify(Span<byte> ram)` that
   only invokes the sink). Check each call site: where a wait calls both `ClassicVramFlush.Run` and `ClassicNmi.Frame` for one
   NMI, the sink must fire once, not twice (add a flag or call `Notify` only from one of them; document the rule in the
   `ClassicNmi` summary).
3. `ClassicMatchStep.Run(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, ClassicApu? apu, ClassicNmi.FrameSink? sink)`
   new overload; the existing overloads pass `null`. The post-step loop calls `sink(ram)` then `ClassicSoundDriver.Update`
   for each frame.
4. `FrameHookTests.cs`:
   - (a) without a sink the RAM after 2000 headless steps (seed as in `HeadlessMatchRunTests`) equals the RAM produced
     by the old code path (run the same steps twice: once via the old overload, once via the new one with `null`);
   - (b) with a counting sink, steps in play produce exactly `$05E6` calls each;
   - (c) a step that runs the results screen fade produces one call per waited NMI (count NMI waits in the listing of the
     path you choose, write the expected number in the test with the address list).

## Do not
- Do not change any behaviour when no sink is passed. Run the **whole** Core test project.
- Do not touch `ClassicMatch.cs` (owned by E3).
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~FrameHookTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release
python scripts/tasks.py --check
```
```
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
```
Expected: the whole Core suite passes with the same counts as before (397 passed, 2 skipped at the time of writing, plus your new tests).

## Done when
- [ ] The ROM test ran (not skipped) and printed its call count; the count is in `NOTES.md`.
- [ ] Every branch of the routine is covered by the test (the path set is asserted).
- [ ] Hanging/unsupported inputs throw `NotSupportedException` and have their own test.
- [ ] The whole `tests/Game.Presentation.Tests` project passes; `python scripts/tasks.py --check` shows no new warning.
- [ ] `NOTES.md` lists files, confirmed findings (with ROM addresses), hypotheses, test results, handoff.
- [ ] `status: done`, `owner:` empty, committed as `E4.3.m: <summary>`.
