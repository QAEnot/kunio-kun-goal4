---
id: E4.3.n
title: ClassicPresentation: run a match and produce a frame per NMI
status: todo
estimate: 60m
depends: E4.3.b, E4.3.o, E4.3.g, E4.3.h, E4.3.i, E4.3.j, E4.3.k, E4.3.u, E4.3.m
scope: src/Game.Presentation/ClassicPresentation.cs; tests/Game.Presentation.Tests/ClassicPresentationTests.cs; tasks/E4-client/E4.3-presentation-port/n-presentation-host/
owner:
assignee: claude
needs: rom, mesen
---

# E4.3.n ClassicPresentation: run a match and produce a frame per NMI

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicPresentation` runs Core logic steps and produces one rendered `PpuFrame` per NMI, exactly as the console: presentation leaves run inside the step, the NMI port runs every frame, the HUD split is applied when the IRQ is enabled.

## Context
Pieces: `IClassicStepHost` (Core) is called before every leaf; `ClassicHeadlessHost.IsPresentation` lists the presentation leaves; `ClassicMatchStep.Run(ram, rom, host, apu, sink)` with an `IClassicFrameSink` (E4.3.m) reports each full NMI (`Nmi`), each wait-kind NMI of 07:ECA9 (`WaitNmi`: a frame without NMI work) and each direct 07:EFAD call (`VramUpload`: VRAM writes without a frame), always before their RAM effects; `ClassicNmiFrame` (E4.3.b), `ClassicHudSplit` (E4.3.o) and the leaf ports; `ScanlineRenderer` with a `DotHook`. The CPU's I flag: `CLI` at 07:C469 and 07:D01D, `SEI` at 07:C73F and reset (PRESENTATION.md); track it from the leaves/branches Core reports and document how.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/ClassicPresentation.cs`
- `tests/Game.Presentation.Tests/ClassicPresentationTests.cs`

## Read first
- `src/Game.Core/ClassicHeadlessHost.cs`, `src/Game.Core/ClassicMatchStep.cs`, `src/Game.Core/ClassicMatch.cs` (read only)
- All `src/Game.Presentation/Port/*.cs`, `src/Game.Presentation/Ppu/ScanlineRenderer.cs`
- `tests/Game.Core.Tests/HeadlessMatchRunTests.cs` (how a headless match is started)

## Steps
1. `ClassicPresentation.cs`: `public sealed class ClassicPresentation : IClassicStepHost` wrapping a `ClassicHeadlessHost`
   (pads) and a `PpuState`/`PpuBus`/`ScanlineRenderer`. `Execute` runs the presentation leaf ports at their place
   (far `$01` → `ClassicSpriteOam`, far `$11` → `ClassicSpriteFlicker`, far `$03` → `ClassicSetupText` with
   `ClassicCpuSpace.FarCallEffects`, `DE0B`, `DE47`, `F3A5`, `E3D9`); other unported leaves throw as the headless host does.
2. `public void Step(Span<byte> ram, ClassicPrgRom rom, ReadOnlySpan<byte> pads, Action<PpuFrame> frame)`: runs
   `ClassicMatchStep.Run(ram, rom, this, apu, sink)` with a sink that: on `Nmi` runs `ClassicNmiFrame.Run` on the RAM and
   renders a frame (with the `ClassicHudSplit` schedule via the `DotHook` when the I flag is clear); on `WaitNmi` renders a
   frame from the current PPU state without NMI work; on `VramUpload` runs `ClassicVramDispatch.Run` (no frame). Note:
   `ClassicNmiFrame` also runs the sound driver; Core already runs it for these NMIs, so pass `apu: null` there or skip it
   (decide and test that the sound RAM `$0700..$07FF` is not advanced twice).
3. Tests: (a) a headless match (seed 12345, as `HeadlessMatchRunTests`) runs 3000 steps through `ClassicPresentation`
   without exceptions and with the same RAM hash as the plain headless run for every byte the simulation owns (document the
   presentation-owned bytes you exclude: OAM buffer, queues, particles, `$51`, `$55`, NMI scratch); (b) with the PPU dumps
   present: start from a capture state matching a dump (`research/traces/events/scout-*.mss` is a savestate, not RAM — if no
   RAM capture matches a dump frame, record that in `NOTES.md` and create a follow-up leaf proposal for a capture that saves
   RAM and PPU together).

## Do not
- Do not change any port or Core file; problems go to `## Handoff`.
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~ClassicPresentationTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release
python scripts/tasks.py --check
```
Expected: all tests pass, the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [ ] The ROM test ran (not skipped) and printed its call count; the count is in `NOTES.md`.
- [ ] Every branch of the routine is covered by the test (the path set is asserted).
- [ ] Hanging/unsupported inputs throw `NotSupportedException` and have their own test.
- [ ] The whole `tests/Game.Presentation.Tests` project passes; `python scripts/tasks.py --check` shows no new warning.
- [ ] `NOTES.md` lists files, confirmed findings (with ROM addresses), hypotheses, test results, handoff.
- [ ] `status: done`, `owner:` empty, committed as `E4.3.n: <summary>`.
