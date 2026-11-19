---
id: E4.3.c
title: VRAM upload queues and HUD rows (07:EFE5, D61A/D6CF, F340)
status: todo
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicVramUpload.cs; tests/Game.Presentation.Tests/Port/VramUploadTests.cs; tasks/E4-client/E4.3-presentation-port/c-vram-queues/
owner:
assignee: claude
needs: rom
---

# E4.3.c VRAM upload queues and HUD rows (07:EFE5, D61A/D6CF, F340)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicVramUpload` reproduces three pieces of the NMI's VRAM work exactly like the ROM: the generic upload queues (07:EFE5..F0B3), the frame-1 HUD attribute row (07:D61A with 07:D6CF) and the frame-2 work (07:F340..F3A4).

## Context
During the match, 07:EFAD does different VRAM work in each of the three frames of a logic step (PRESENTATION.md, "VRAM uploads"). This leaf ports the three bodies; leaf E4.3.p ports the dispatcher that chooses between them. Core already ports the RAM side of the queues as `src/Game.Core/Screens/ClassicVramFlush.cs` (it does not write the PPU); your RAM effects must equal it for the queue bytes.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicVramUpload.cs`
- `tests/Game.Presentation.Tests/Port/VramUploadTests.cs`

## Read first
- `python research/tools/asm.py list 07 EFE5 --max 120` (queues, ends at the `RTS` at F0B3)
- `python research/tools/asm.py list 07 D61A --max 60` and `... list 07 D6CF --max 20`
- `python research/tools/asm.py list 07 F340 --max 60` (note `JMP EFE5` when a queue is pending)
- `src/Game.Core/Screens/ClassicVramFlush.cs` (RAM effects, the `$21` length rule)
- RAM names: `Kunio-kun_source/bank_ram.inc` (`ram_байт_2006_hi_атрибуты` = $0693 etc.)

## Steps
1. Create `src/Game.Presentation/Port/ClassicVramUpload.cs`, `public static class ClassicVramUpload` with:
   - `public static void Queues(Span<byte> ram, PpuBus bus)` — 07:EFE5..F0B3. Three queues in this order:
     attribute (head `$0693`, address low `$0694`, length `$0695`, data `$0696..`, increment bit `$0690`),
     graphics (head `$06B6`, `$06B7`, `$06B8`, data `$06B9..`, bit `$0691`), palette (head `$06D9`, `$06DA`, `$06DB`,
     data `$06DC..`, bit `$0692`). For each queue whose head is < $80: `$4C = ($4C & $FB) | bit`,
     write `$2000`, clear the bit byte, read `$2002`, write `$2006` hi then lo, then `length` bytes to `$2007`,
     then head := `$FF`. Length ≥ `$21` loops forever in the ROM (`BCS` back): throw `NotSupportedException`.
     Follow the listing exactly (for example where the loop re-reads the length).
   - `public static void Frame1Hud(Span<byte> ram, PpuBus bus)` — 07:D61A..D628 and the `D629` path, including 07:D6CF.
   - `public static void Frame2(Span<byte> ram, PpuBus bus)` — 07:F340..F3A4: if any queue head is < $80 → `Queues`;
     else, when `$59` equals its copy `$5A` (`ram_копия_подтипа_экрана`) and is 2 or 6, the six HUD tiles `$05A5..$05AA`
     (written X = 5 down to 0) to `$2A2D`; then (F382) for each footprint X = `$05F0`-1 .. 0: `$2002` read,
     `$2006` := `$05E8,X`, `$05EC,X`, `$2007` := `$FF`.
2. Tests in `tests/Game.Presentation.Tests/Port/VramUploadTests.cs`:
   - `QueuesMatchRom`: entry `0xEFE5`, banks `12, 13`, ≥ 3000 random cases. Constrain: each head is either `$FF`
     (≈ 1/3) or a valid PPU address high byte `$20..$3F`; each length `0..$20`; increment bytes `0` or `4`. Also assert
     that the RAM after the port equals `ClassicVramFlush.Run` applied to the same input for bytes `$0690..$06FF` and `$4C`
     (call it on a third copy with `$58 = 1` so its sub-screen guard does not throw).
   - `Frame1HudMatchesRom`: entry `0xD61A`, ≥ 2000 cases covering `$59` ∈ {0..7} and `$59` equal / not equal to its copy.
   - `Frame2MatchesRom`: entry `0xF340`, ≥ 3000 cases: queues pending vs not, `$59` 2/6/other, footprint count 0..4.
   - `LongQueueThrows`: a queue with length `$21` → `NotSupportedException`.

## Do not
- Do not port the dispatcher 07:EFAD..EFE2 (that is E4.3.p) or 07:F0B4 (E4.3.w).
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~VramUploadTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.c: <summary>`.
