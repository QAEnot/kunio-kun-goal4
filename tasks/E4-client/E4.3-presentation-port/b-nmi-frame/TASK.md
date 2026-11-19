---
id: E4.3.b
title: NMI frame composition (07:FBBB, FBDF, FC3D, FCC1..FCD8)
status: done
estimate: 60m
depends: E4.3.p, E4.3.e, E4.3.f, E4.3.r, E4.3.s
scope: src/Game.Presentation/Port/ClassicNmiFrame.cs; tests/Game.Presentation.Tests/Port/NmiFrameTests.cs; tasks/E4-client/E4.3-presentation-port/b-nmi-frame/
owner:
assignee: claude
needs: rom
---

# E4.3.b NMI frame composition (07:FBBB, FBDF, FC3D, FCC1..FCD8)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicNmiFrame.Run` reproduces one NMI exactly (both variants FBDF and FC3D), composed from the existing ports, with the sound driver of Core.

## Context
PRESENTATION.md "Interrupt entry" lists the order. The handler saves `$4E`, the bank id of the bank mapped at `$8000` when the NMI hit (`LDA $BFFF`), `$0C` and `$0D`, and restores them at FCC3..FCD8 (EED3 with the saved bank, `$4E` and `$8000` := saved `$4E`). The wait variant FBCB (`$4F` bits 7 and 6 clear) unwinds the caller's stack: do not port it here (E4.3.n handles waits).

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicNmiFrame.cs`
- `tests/Game.Presentation.Tests/Port/NmiFrameTests.cs`

## Read first
- `python research/tools/asm.py list 07 FBBB --max 200` (FBBB..FCD8)
- `python research/tools/asm.py list 07 C308 --max 10` (sound: EED3 to bank 0, 00:8183, then C368 restores the bank)
- `src/Game.Core/Sound/ClassicSoundDriver.cs` (`Update(ram, rom, apu)`)
- The ports from E4.3.p, e, f, r, s (read only)

## Steps
1. `ClassicNmiFrame.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, ClassicApu? apu, int interruptedSourceBank)`.
   - `$4F` bit 7 or 6 decides FBDF vs FC3D exactly as FBBB..FBC8 do; both clear → `throw new NotSupportedException("FBCB wait NMI")`.
   - EE5A → `bus.Write(0x2003, 0)` then `bus.OamDma(ram.Slice(0x200, 0x100), 2)`.
   - EFAD → `ClassicVramDispatch.Run`.
   - CHR R0/R1 (and R5 for FC3D) writes as listed, scroll, PPUCTRL.
   - FC3D only: `$55` := 0, `$C000/$C001/$E001` writes, then `ClassicWeatherA.D993`, `ClassicWeatherA.D891`,
     `ClassicWeatherB.DB78`, `ClassicWeatherC.DA81`, `ClassicWeatherD.DCB1` in the ROM's order.
   - C308: `ClassicBanks.SwitchPrg(ram, bus, 0)`, `ClassicSoundDriver.Update(ram, rom, apu)`, then the restore of C368
     (read it: it switches back to the bank C308 saved from `$BFFF`).
   - `$51` += 1; the exit FCC3..FCD8.
2. Test `NmiFrameTests.MatchesRom`: `runner.StopAt = 0xFCD8`, entry `0xFBBB`, banks `2*b, 2*b+1` with `b` = the interrupted
   source bank (use 6 and 3), `interruptedSourceBank = b`, ≥ 2000 cases for each variant (`$4F` = `$80`, `$40`, `$C0`), with the
   constraints of the called ports. Compare RAM, PPU/mapper writes, and the APU writes (`ClassicApu.Write` log vs ROM writes to
   `$4000..$4017`, as `tests/Game.Core.Tests/Sound/ClassicSoundDriverTests.cs` does).

## Do not
- Do not port FBCB (wait NMI) or the IRQ (E4.3.o).
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~NmiFrameTests" --logger "console;verbosity=detailed"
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
- [x] `status: done`, `owner:` empty, committed as `E4.3.b: <summary>`.
