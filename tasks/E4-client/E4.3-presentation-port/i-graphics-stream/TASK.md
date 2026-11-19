---
id: E4.3.i
title: Graphics streaming into the queues (07:DE47, E15B)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicGraphicsStream.cs; tests/Game.Presentation.Tests/Port/GraphicsStreamTests.cs; tasks/E4-client/E4.3-presentation-port/i-graphics-stream/
owner:
assignee: codex
needs: rom
---

# E4.3.i Graphics streaming into the queues (07:DE47, E15B)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicGraphicsStream.Run` reproduces 07:DE47 with 07:E15B (РІвЂ°в‚¬ 400 instructions; uses EED3): it fills the upload queues while the camera scrolls.

## Context
Skipped by the headless host today. If it does not fit in 60 minutes, follow tasks/README.md rule 8.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicGraphicsStream.cs`
- `tests/Game.Presentation.Tests/Port/GraphicsStreamTests.cs`

## Read first
- `python research/tools/asm.py list 07 DE47 --max 450`, `... list 07 E15B --max 20`

## Steps
1. `ClassicGraphicsStream.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)` (EED3 via
   `ClassicBanks.SwitchPrg`; ROM tables of the bank it maps: `ClassicRomAddress.Source(<bank>, ...)`).
2. Test `GraphicsStreamTests.MatchesRom`: entry `0xDE47`, banks `12, 13`, РІвЂ°Тђ 3000 cases, plus all `*.csv.start.txt`
   capture states (see E4.3.g's card for loading them).

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~GraphicsStreamTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.i: <summary>`.
