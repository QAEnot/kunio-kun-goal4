# Mesen2 setup and manual trace capture (Windows)

## Availability and automation

Confirmed local executable: `E:\kunio-kun\Mesen2\Mesen.exe`. Windows version
metadata: FileVersion `2.1.1`, ProductVersion
`2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1`.
The earlier availability note was incomplete; the workspace copy is present.
The script is source-checked against that commit, but has not been run inside
the GUI here. Runtime capture and callback-to-debugger comparison remain Unknown.

API evidence pinned to that build:

- [LuaDocumentation.json](https://github.com/SourMesen/Mesen2/blob/137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1/UI/Debugger/Documentation/LuaDocumentation.json): callback signatures, exec/write timing, address conversion and enums.
- [LuaApi.cpp](https://github.com/SourMesen/Mesen2/blob/137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1/Core/Debugger/LuaApi.cpp): flat state table and frameCount.
- [NesCpu.cpp](https://github.com/SourMesen/Mesen2/blob/137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1/Core/NES/NesCpu.cpp) and [Serializer.cpp](https://github.com/SourMesen/Mesen2/blob/137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1/Utilities/Serializer.cpp): cpu.a/x/y/sp/ps state keys.

## Automated capture to perform in the GUI

1. Open the ROM and pause in the NES debugger. Open the Lua Script window
   from the debugger's Tools menu. Enable the scripting setting allowing
   `io`/`os` access. Labels may vary with UI language.
2. Existing captures are preserved. Load
   `research/mesen/capture.lua`. Check its output path before running.
   The current script chooses a unique timestamped filename under research/traces/ and
   logs it. It never writes emulated memory. It also writes a .meta.txt sidecar.
3. Set an execution breakpoint at `$FFF4` and power cycle using Mesen's UI.
   If power cycling stops scripts, reload the script while paused at this
   breakpoint, before stepping the JMP. Start a fresh capture after any reset
   if unsure about script lifecycle. A warm reset is a separate experiment.
4. First validate with a short capture: compare the row at `$FD8F` with the
   debugger CPU registers and fixed-bank file offset `0x1FD9F`. Compare a
   write callback at `$EEDC` with a write breakpoint at `$8000`, including
   address/value. Report any missing-state-key error verbatim.
5. Resume without input. The current safety limit is 100,000 exec callbacks, after
   which the script flushes and pauses emulation. Stop the script to close
   the CSV. For longer coverage increase `maxInstructions` and repeat with
   a new filename. The limit is an instruction count, not a frame count.
   For the next targeted movement captures use maxFrames=8 and
   maxInstructions=150000; see RAM_MAP.md. Stop the script normally after the
   pause to close CSV and metadata. A limit stop is an incomplete excerpt.
6. Keep a capture spanning natural NMI entries `$FFF1/$FBBB` and IRQ entries
   `$FFF7/$FCD9`. A single complete CSV is preferred. Do not load savestates
   or rewind while recording. No IRQ hit means only absence during that range.
7. Repeat the same cold-start/no-input experiment as `reset-b.csv`; preserve
   the first as `reset-a.csv`. Log RAM power-on settings/randomization and
   actual starting frame. Do not assume two cold boots have identical RAM.

CPU state belongs to exec snapshots; writes are separate events. The script
records all CPU writes by default; `captureAllWrites=false` restricts to mapper
space. It flushes every 4096 instructions and on stop; use normal stop before
sharing. Capture may be large and slow. See TRACE_FORMAT.md for timing limits.
No dynamic findings are claimed until these files have been checked.

Official references: [Mesen2 releases](https://github.com/SourMesen/Mesen2/releases)
and [Mesen2 repository](https://github.com/SourMesen/Mesen2). The archived
repository identifies 2.1.1 as its latest stable release; record the exact
version/build that you use.

## Prepare a reproducible session

1. Open the unmodified local ROM in Mesen2. Do not apply patches, cheats or
   fan translations. Do not use a save state for the cold-reset capture.
2. Record the version shown by the application and verify the image hash in
   PowerShell:

   ```powershell
   Get-FileHash "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" -Algorithm SHA256
   ```

   Expected SHA-256:
   `39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
3. Open the CPU debugger and its instruction trace/logger, if available in that
   build. Capture frame number, PC, A/X/Y, SP and status P for each instruction.
4. Record the starting frame, inputs, reset/power-cycle method, timing/region
   setting and whether the emulator was paused or frame-advanced.

## Capture RESET

1. Add execution breakpoints at `$FFF4` (RESET vector JMP) and `$FD8F`
   (handler entry). Power-cycle/reset the emulated system and note both hits;
   bytes at those sites are confirmed in `BOOT_ANALYSIS.md`.
2. Start the trace at `$FD8F`. Run without inputs through startup until the
   first stable menu/wait state, recording the frame range and any inputs.
   Do not infer the meaning of RAM values while capturing.
3. Add CPU write breakpoints covering `$8000-$FFFF` if the debugger supports
   address ranges or masked addresses. MMC3 decodes the four windows
   `$8000-$9FFF`, `$A000-$BFFF`, `$C000-$DFFF`, `$E000-$FFFF`; preserve the exact
   bus address and value for every hit, including aliases. If the build cannot
   log these ranges and only permits individual breakpoints, record that
   limitation and treat the resulting write capture as incomplete.

## Capture NMI and IRQ

1. For NMI, add execution breakpoints at `$FFF1` and `$FBBB`. Capture the
   debugger trace and mapper-write hits through several frames, including frame
   numbers. Do not force an interrupt unless the emulator provides a documented
   control for doing so; record the natural test condition.
2. For IRQ, add execution breakpoints at `$FFF7` and `$FCD9`. Capture the first
   natural hits during the same documented startup/play state. If no hit occurs,
   report that fact and the number of frames observed rather than manufacturing
   an IRQ event.
3. At each mapper write, preserve the current instruction PC, CPU registers,
   frame, exact write address/value and MMC3 mode/R6/R7 immediately before the
   writing instruction. If the debugger stops after the bus write, retain its
   raw log and note that timing; do not label post-write state as pre-write.

Menu names and breakpoint controls vary by Mesen build. If the trace logger
does not expose a required field, leave the raw log unchanged and note the
missing field in metadata instead of fabricating it.

## Files to send for the next stage

Place local captures under ignored `research/traces/`; do not include the ROM.
Send these files back:

- Prefer `reset-a.csv` and `reset-b.csv`: complete Lua event captures including
  startup, NMI/IRQ entries and mapper writes. Separate files below are only
  necessary for the manual fallback.
- `reset.csv`: instruction-state trace from `$FD8F` through startup.
- `nmi.csv`: instruction-state trace for observed NMI entries.
- `irq.csv`: instruction-state trace for observed IRQ entries, or an
  absent-event note with the observed frame count.
- `mmc3_writes.csv`: all write-breakpoint hits with exact bus address/value
  and CPU state.
- `metadata.txt`: ROM SHA-256, Mesen version/build, reset method, timing/region,
  frame/cycle ranges, inputs and debugger pause/logging caveats.
- Original unmodified trace-logger exports when available.

Normalize captures to the columns in [TRACE_FORMAT.md](TRACE_FORMAT.md) only
after preserving the originals. The repository excludes trace data from Git.

## Source-guided movement capture (2026-11-08)

The supplied disassembly matches 128,909 PRG bytes of the local ROM. See
[SOURCE_MECHANICS.md](SOURCE_MECHANICS.md) before the next movement capture.
Prioritize integrator `06:9B95`, physical MMC3 bank 12 / file `0x19BA5`, and
the listed coordinate/velocity arrays. Source bank numbers use 16 KiB units;
the trace tools use 8 KiB units. Verify mapping when breaking at CPU `$9B95`.
Existing boot validation remains useful for checking the recorder, but further
boot captures are not a prerequisite for this targeted gameplay experiment.
