---
id: E8.e
title: DMC sample bytes in the classic pack
status: done
estimate: 45m
depends: E4.6.c
scope: src/Game.Content/Packs/; tools/Kunio.PackBuilder/; tests/Game.Content.Tests/; docs/CONTENT_PACKS.md; godot/Scripts/Audio/ApuPlayer.cs; godot/Scripts/Loop/MatchRunner.cs; tasks/E8-classic-pack/e-dmc-samples/
owner:
assignee: claude
needs: rom
---

# E8.e DMC sample bytes in the classic pack

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The classic pack contains the PRG bytes the APU's DMC channel plays, so pack mode sounds like ROM mode
(`KUNIO SMOKE AUDIO ... dmc_missing=0` with the pack).

## Context
The pack's PRG ranges come from the read inventory (E8.a): bytes Core reads. DMC samples are fetched by the APU,
not by Core, so they are missing: E4.6.c measured `dmc_missing=811` reads in the first 3 s of a capture with the pack,
0 with the ROM (`godot/Scripts/Audio/ApuPlayer.cs`, `ReadDmc`). The driver sets the sample from stream command $1E
(`ClassicSoundDriver.cs`, 8600: `$0741` address byte, `$0753` length byte, `$074A` rate/loop) and writes
`$4012/$4013` in 865F; the sample is `$C000 + A*64`, `L*16 + 1` bytes, fixed bank (PRG `0x1C000 + addr - 0xC000`).

## Read first
- `src/Game.Core/Sound/ClassicSoundDriver.cs` (8600, 865F), `src/Game.Content/Packs/ClassicPackBuilder.cs`,
  `tasks/E8-classic-pack/a-read-inventory/`, `godot/Scripts/Audio/ApuPlayer.cs` (`ReadDmc`).

## Steps
1. Find every (A, L) pair the driver can write: walk the sound streams for command $1E (or record the `$4012/$4013`
   writes over all sound ids via `ClassicSoundDriver.Request`/`Update`), with evidence in `NOTES.md`.
2. Add those ranges to the pack (as display/audio data, a separate file kind, so the gameplay hash stays
   `176169a5…` if that hash covers only gameplay ranges; check how it is computed first).
3. Test in `tests/Game.Content.Tests`; smoke with the pack shows `dmc_missing=0`.

## Do not
- Do not commit ROM data or the pack.

## Verify
```
./scripts/Test-GodotClient.ps1 -Capture E:/kunio-kun/research/traces/a5-field-a-232e7de4.csv.start.txt
```
Expected: `KUNIO SMOKE AUDIO ... dmc_missing=0`.

## Done when
- [x] `NOTES.md` lists files, what was verified and how (numbers), what was NOT verified, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning.
- [x] `status: done`, `owner:` empty, committed as `E8.e: <summary>`.
