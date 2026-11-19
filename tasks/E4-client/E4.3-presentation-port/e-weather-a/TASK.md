---
id: E4.3.e
title: Weather particles I (07:D993, 07:D891)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicWeatherA.cs; tests/Game.Presentation.Tests/Port/WeatherATests.cs; tasks/E4-client/E4.3-presentation-port/e-weather-a/
owner:
assignee: codex
needs: rom
---

# E4.3.e Weather particles I (07:D993, 07:D891)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicWeatherA` reproduces the NMI weather routines 07:D993 (`$0466` = `$81/$01`) and 07:D891 (`$82/$02`): initialisation from the RNG bytes `$45/$46` and animation of the particle table `$0100..$0140` (and OAM if they write it).

## Context
PRESENTATION.md "Weather particles in the NMI". The `$8x` value means "initialise" and is replaced by `$0x`. Note: `$0100..$01BF` is data in this game, and `PortTestKit.AssertRam` compares it.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicWeatherA.cs`
- `tests/Game.Presentation.Tests/Port/WeatherATests.cs`

## Read first
- `python research/tools/asm.py list 07 D993 --max 120` and `... list 07 D891 --max 160`

## Steps
1. `ClassicWeatherA.cs`: `public static void D993(Span<byte> ram)` and `public static void D891(Span<byte> ram)`
   (add `ClassicPrgRom rom` only if the routine reads ROM tables).
2. Tests: `D993MatchesRom`, `D891MatchesRom`: entries `0xD993`, `0xD891`, banks `12, 13`, РІвЂ°Тђ 3000 cases each with
   `$0466` РІв‚¬в‚¬ {its two values, plus other values to cover the early `RTS`}. Run sequences: 1 init call then 20 animation calls
   on the same RAM (ROM and port each on their own copy) to cover the steady state.
3. In `NOTES.md`, answer PRESENTATION.md's open question: do these routines write OAM (`$0200..$02FF`)?

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~WeatherATests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.e: <summary>`.
