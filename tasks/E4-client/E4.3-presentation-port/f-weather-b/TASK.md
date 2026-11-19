---
id: E4.3.f
title: Weather particles II (07:DB78)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicWeatherB.cs; tests/Game.Presentation.Tests/Port/WeatherBTests.cs; tasks/E4-client/E4.3-presentation-port/f-weather-b/
owner:
assignee: codex
needs: rom
---

# E4.3.f Weather particles II (07:DB78)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicWeatherB.DB78` reproduces 07:DB78 (`$0466` = `$83/$03`).

## Context
Same as E4.3.e (read its card), another weather effect.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicWeatherB.cs`
- `tests/Game.Presentation.Tests/Port/WeatherBTests.cs`

## Read first
- `python research/tools/asm.py list 07 DB78 --max 180`

## Steps
1. `ClassicWeatherB.cs`: `public static void DB78(Span<byte> ram)`.
2. Test `DB78MatchesRom`: entry `0xDB78`, banks `12, 13`, РІвЂ°Тђ 3000 cases, init + 20 animation calls per sequence.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~WeatherBTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.f: <summary>`.
