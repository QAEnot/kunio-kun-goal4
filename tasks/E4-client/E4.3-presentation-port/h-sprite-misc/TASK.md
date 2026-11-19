---
id: E4.3.h
title: Sprite flicker, background bank, HUD buffer (far $11, 07:DE0B, 07:F3A5)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicSpriteFlicker.cs; src/Game.Presentation/Port/ClassicBackgroundBank.cs; src/Game.Presentation/Port/ClassicHudBuffer.cs; tests/Game.Presentation.Tests/Port/SpriteMiscTests.cs; tasks/E4-client/E4.3-presentation-port/h-sprite-misc/
owner:
assignee: codex
needs: rom
---

# E4.3.h Sprite flicker, background bank, HUD buffer (far $11, 07:DE0B, 07:F3A5)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
Three small presentation leaves of the logic step reproduced exactly: far `$11` РІвЂ вЂ™ 03:BF23 (97 instructions), 07:DE0B (26, calls EE7D) and 07:F3A5 (35).

## Context
All three are skipped by the headless host today (`ClassicHeadlessHost.IsPresentation`).

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicSpriteFlicker.cs`
- `src/Game.Presentation/Port/ClassicBackgroundBank.cs`
- `src/Game.Presentation/Port/ClassicHudBuffer.cs`
- `tests/Game.Presentation.Tests/Port/SpriteMiscTests.cs`

## Read first
- `python research/tools/asm.py list 03 BF23 --max 140`, `... list 07 DE0B --max 40`, `... list 07 F3A5 --max 50`

## Steps
1. `ClassicSpriteFlicker.Run(Span<byte> ram, ClassicPrgRom rom)` (03:BF23), `ClassicBackgroundBank.Run(Span<byte> ram,
   ClassicPrgRom rom, PpuBus bus)` (07:DE0B; use `ClassicBanks.BackgroundChr` for EE7D), `ClassicHudBuffer.Run(Span<byte> ram,
   ClassicPrgRom rom)` (07:F3A5). Drop the `rom`/`bus` parameter where the routine does not need it.
2. Tests in `SpriteMiscTests.cs`: one `[SkippableFact]` per routine (entries `0xBF23` banks `6, 7`; `0xDE0B` and `0xF3A5`
   banks `12, 13`), РІвЂ°Тђ 2000 cases each, all branches.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~SpriteMiscTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.h: <summary>`.
