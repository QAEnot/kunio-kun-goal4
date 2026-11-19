---
id: E4.3.o
title: HUD split IRQ handler as a raster schedule (07:FCD9)
status: todo
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicHudSplit.cs; tests/Game.Presentation.Tests/Port/HudSplitTests.cs; tasks/E4-client/E4.3-presentation-port/o-hud-split/
owner:
assignee: claude
needs: rom, mesen
---

# E4.3.o HUD split IRQ handler as a raster schedule (07:FCD9)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicHudSplit` reproduces the IRQ handler 07:FCD9: its RAM effects and its register writes, each tagged with the scanline and dot at which it happens on the console, so the `ScanlineRenderer` hook can apply them.

## Context
PRESENTATION.md "IRQ: the HUD split" (paths FD0F and FD4C, measured dots). On the console the IRQ fires on line 184 only while the CPU's I flag is clear; deciding that is E4.3.n's job, not yours. The PPU dumps in `research/traces/ppu/` (private; `scripts/Invoke-PpuDump.ps1`) contain the real dots: lines starting with `w 184 ` / `w 185 `.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicHudSplit.cs`
- `tests/Game.Presentation.Tests/Port/HudSplitTests.cs`

## Read first
- `python research/tools/asm.py list 07 FCD9 --max 120` (ends at the shared exit FCC3..FCD8)
- `tests/Game.Presentation.Tests/MesenFrameTests.cs` (dump format; `Dump.Load` is `internal` and usable from your test)
- `src/Game.Presentation/Ppu/ScanlineRenderer.cs` (`DotHook`)

## Steps
1. `ClassicHudSplit.cs`:
   - `public readonly struct RasterWrite { public int Line { get; } public int Dot { get; } public int Address { get; } public byte Value { get; } }`
     (constructor with the four values). `Address` `0x2002` with `Value` 0 means a `$2002` read.
   - `public static IReadOnlyList<RasterWrite> Run(Span<byte> ram, int interruptedSourceBank)`: performs the handler's RAM
     effects (`$4C`, `$55`, `$0C/$0D` saved and restored, `$4E`) and returns the writes in order, including the exit's
     bank restore (FCC3..: `ClassicBanks`-equivalent writes of EED3 for `interruptedSourceBank`, then `$8000` := saved `$4E`).
   - Dots: from the dumps, for each path take every frame's `(line, dot)` of each write and use the **median**; put the
     numbers in a commented table in the code with the dump file names they come from.
2. Tests in `HudSplitTests.cs`:
   - `RamAndWritesMatchRom`: `runner.StopAt = 0xFCD8`, entry `0xFCD9`, banks `12, 13`, ≥ 2000 cases covering `$59` = 1,
     `$59` = 3 with and without `($5C & 3) | $0559 | $055B`, other `$59`, `$052D` bit 6 set/clear. Compare RAM and the
     sequence of (address, value) — not the dots.
   - `ScheduleReproducesMesenFrames` (skippable when no dumps): for every dump frame that contains a write on line 184,
     replace the dump's accesses on lines 184/185 by `Run(...)`'s schedule (RAM from a fresh array is enough: the bytes the
     handler reads are `$59`, `$5C`, `$0559`, `$055B`, `$052D`, `$4C`; take them from the dump's writes/state or set them so the
     same path is chosen) and require the rendered frame to stay pixel-identical with Mesen (reuse `MesenFrameTests.Render`
     logic: copy the method into your test, do not edit `MesenFrameTests.cs`).

## Do not
- Do not decide whether the IRQ is taken (I flag): that is E4.3.n.
- Do not edit `MesenFrameTests.cs` or the renderer.
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~HudSplitTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.o: <summary>`.
