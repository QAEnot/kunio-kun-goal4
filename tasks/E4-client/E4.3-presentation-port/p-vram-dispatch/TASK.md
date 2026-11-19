---
id: E4.3.p
title: VRAM work dispatcher of the NMI (07:EFAD..EFE2)
status: done
estimate: 45m
depends: E4.3.c, E4.3.w, E4.3.q
scope: src/Game.Presentation/Port/ClassicVramDispatch.cs; tests/Game.Presentation.Tests/Port/VramDispatchTests.cs; tasks/E4-client/E4.3-presentation-port/p-vram-dispatch/
owner:
assignee: claude
needs: rom
---

# E4.3.p VRAM work dispatcher of the NMI (07:EFAD..EFE2)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicVramDispatch.Run` reproduces 07:EFAD..EFE2 completely: it chooses the queues, the frame-0/1/2 match work or far `$04`, using the ports of E4.3.c, E4.3.w and E4.3.q.

## Context
See PRESENTATION.md "VRAM uploads" for the decision table (`$58`, `$59`, `$51`, `$05E8`). The far `$04` path is `JMP C244` = `LDA #$04 / JMP C344`: C344 switches to bank 01 and back (07:EED3 writes!), stores the target in `$F6/$F7`. Use `ClassicCpuSpace.FarCallEffects(ram, rom, 4)` for its RAM effects, `ClassicBanks.SwitchPrg` for the bank writes (to bank 01 before the call, back to the previous bank after; read C344..C36C to get the order right) and `ClassicFootprints.Run` for the body.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicVramDispatch.cs`
- `tests/Game.Presentation.Tests/Port/VramDispatchTests.cs`

## Read first
- `python research/tools/asm.py list 07 EFAD --max 30`, `... list 07 C344 --max 30`
- `src/Game.Core/ClassicCpuSpace.cs` (`FarCallEffects`)
- The classes from E4.3.c, E4.3.w, E4.3.q (read only)

## Steps
1. `ClassicVramDispatch.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)`.
2. Test `VramDispatchTests.MatchesRom`: entry `0xEFAD`, banks `12, 13`, ≥ 4000 cases covering every row of the decision table
   (`$58` 0/≠0; `$59` 0..$0F; `$51` 0/1/2..; `$05E8` 0/≠0). Constrain queue lengths ≤ `$20` and the bytes the called
   ports need (copy their constraints).

## Do not
- Do not change the ports of E4.3.c/w/q; report problems under `## Handoff`.
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~VramDispatchTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release
python scripts/tasks.py --check
```
Expected: all tests pass, the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [x] The ROM test ran (not skipped) and printed its call count; the count is in `NOTES.md`.
- [x] Every branch of the routine is covered by the test (the path set is asserted).
- [x] Hanging/unsupported inputs throw `NotSupportedException` and have their own test.
- [x] The whole `tests/Game.Presentation.Tests` project passes; `python scripts/tasks.py --check` shows no new warning.
- [x] `NOTES.md` lists files, confirmed findings (with ROM addresses), hypotheses, test results, handoff.
- [x] `status: done`, `owner:` empty, committed as `E4.3.p: <summary>`.
