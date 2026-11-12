# Mesen2 setup and manual trace capture (Windows)

## Availability and automation

Confirmed local executable: `E:\kunio-kun\Mesen2\Mesen.exe`. Windows version
metadata: FileVersion `2.1.1`, ProductVersion
`2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1`.
The earlier availability note was incomplete; the workspace copy is present.
The recorder and A5 input driver have been run in the real emulator through
its headless `--testRunner` mode. GUI menu interaction and callback-to-debugger
visual comparison have not been tested. A5 uses the headless path below.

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

## Stage A5: controlled input captures (2026-11-11)

Goal: recordings from one active cooperative-match savestate with known input,
initial RAM/PRG windows and actual controller bus reads. The oracle must not
adopt RAM, mapping or controller-dependent CPU results. Only PPU/APU reads may
still require adoption. See [A5_CONTROLLED_CAPTURES.md](A5_CONTROLLED_CAPTURES.md).

### Verified automated path

Mesen's own `--testRunner` executes the NES CPU, PPU, APU, mapper and Lua
callbacks. It is an alternative to operating the GUI, not the C# test oracle.
Use an isolated portable copy under ignored `artifacts/a5/mesen/`: copy
`Mesen.exe`, its native DLLs and `settings.json` there. A local `settings.json`
selects portable mode; `--doNotSaveSettings` prevents configuration updates.
Do not copy cheats, patches or auto-resume state. Check region and controller
configuration before preparing the common state.

To reproduce the supplied private FM2 menu prefix, generate a wrapper Lua
file under `artifacts/a5/` with absolute paths:

```lua
KUNIO_A5_PREPARE = {
    movie = "E:/kunio-kun/Kunio-kun_source/_misc/goal3_playoff.fm2",
    savestate = "E:/kunio-kun/research/traces/a5-match.mss",
    log = "E:/kunio-kun/artifacts/a5/prepare.txt",
    screenshot = "E:/kunio-kun/artifacts/a5/prepare.png",
}
dofile("E:/kunio-kun/research/mesen/a5_prepare.lua")
```

Run it with the pinned Mesen executable, the unmodified ROM and these flags:
`--testRunner --doNotSaveSettings --timeout=60 --debug.scriptWindow.allowIoOsAccess=true`.
Wait for the process to exit and inspect its exit code/log. The preparer saves
only when the active match has P1=object 0, P2=object 10, two humans and no
kickoff flag. It does not modify ROM/RAM. It uses the FM2's first 4,000 input
rows and adds Right at frames 660..665 to choose cooperative 2P. This is menu
navigation, not a claim of FCEUX/Mesen movie or cold-boot equivalence.

Then record the matrix from that same savestate:

```powershell
./scripts/Invoke-A5Capture.ps1 -Mesen artifacts/a5/mesen/Mesen.exe -Savestate research/traces/a5-match.mss
```

The runner checks ROM SHA-256 and exact Mesen version, waits for each capture
to finish and records identity metadata. Optional `-Scenarios @('field-a',
'keeper-a')` selects a subset. The default is 26 cases: both roles × idle,
eight directions, A, B, A+B and Right twice. Each lasts 32 NES frames; the
instruction cap is a separate failure guard. Existing captures are preserved.

Inputs are scheduled by logical controller-sampling calls (`07:EDCD`), with
an initial release, then held directions or two-step button presses; the
double-tap uses steps 2 and 5. Every applied port value is logged before
`07:EE06`, and the game RAM hold/press bytes are checked after sampling.

**Pinned-build input workaround:** in commit `137ae7ce`, `LuaApi::SetInput`
calls `lua_settop(lua, 4)` before popping its arguments. It therefore treats
argument 3 as the port and ignores argument 2. `emu.setInput(input, 0, port)`
works for the two ordinary ports in this build. The documented two-argument
form targets port 0 even when passed port 1, so clearing P2 can clear P1.
Do not reuse the workaround on another version. The runner rejects other
builds; the input report independently checks the values sampled by the ROM.
Source: [LuaApi.cpp](https://github.com/SourMesen/Mesen2/blob/137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1/Core/Debugger/LuaApi.cpp#L803-L845).

Validate and replay the completed matrix:

```powershell
$captures = Get-ChildItem research/traces/a5-*.csv -File | Where-Object { $_.Name -notmatch '\.(input|ports)\.csv$' }
python -m research.tools.a5_report @($captures.FullName) --require-suite --output research/traces/a5-report.json
. ./scripts/Use-LocalDotnet.ps1
$env:KUNIO_A5_REPLAY_REPORT = "$PWD/artifacts/a5/replay"
dotnet test Kunio.sln -c Release --logger 'console;verbosity=detailed'
```

Keep one accepted capture per scenario for the matrix report; move experiments
to ignored `artifacts/a5/` before running `--require-suite`. CSV, snapshots,
input/port logs and savestates remain private and are never committed.

### B2 move/release from initialized idle (2026-11-12)

Use the same preparation wrapper with `waitForIdle = true`, save to
`research/traces/b2-idle.mss`, and allow `--timeout=600`. After the initial
match frame it supplies neutral input until P1 is in initialized idle with
zero planar velocity. The accepted state is frame 3522, SHA-256
`c003d89c6921a4e1f9f90ee8d9f42e1e377ea50e9a15b6447269db1babc2fbe6`.

```powershell
./scripts/Invoke-A5Capture.ps1 -Mesen artifacts/a5/mesen/Mesen.exe -Savestate research/traces/b2-idle.mss -Scenarios @('field-right-release','field-up-right-release') -Frames 72 -CapturePrefix b2
```

The first two logical steps are neutral, then direction is held until step
10 and released. `CapturePrefix` defaults to `a5`; use `b2` to keep these
longer experiments outside the original A5 matrix. The recorder instruction
budget scales with the frame window (8..120 frames). Preserve all snapshot,
input and port-read sidecars. See [GROUND_MOVEMENT.md](GROUND_MOVEMENT.md)
for persistent-player checks and the diagonal recording's interaction boundary.

### B3 kickoff input (2026-11-12)

Use preparation option `waitForKickoff = true` instead of `waitForIdle`,
and save to `research/traces/b3-kickoff.mss`. The options are mutually exclusive.
The preparer waits at mapped `04:B850`, with P1/object 0 owning the ball,
P2/keeper 10 and kickoff flag set. The accepted state is frame 3400.

```powershell
./scripts/Invoke-A5Capture.ps1 -Mesen artifacts/a5/mesen/Mesen.exe -Savestate research/traces/b3-kickoff.mss -Scenarios @('field-idle','field-a','field-b','field-up') -Frames 32 -CapturePrefix b3 -AllowKickoff
```

`-AllowKickoff` explicitly relaxes the normal scenario start gate; it does
not change RAM or override the game's routing. Keep the default gate for
A5/B2. These recordings verify input routing; a pass/shot requires separate
player/ball handler verification. Details: [KICKOFF_INPUT.md](KICKOFF_INPUT.md).

### Manual GUI alternative

### One-time preparation

1. Verify the ROM hash (see "Prepare a reproducible session") and record the
   Mesen version from Help → About.
2. In the Lua script settings enable `io`/`os` access (as before).
3. Start a match (any teams) and play until a field player is under your
   control and no kickoff/cutscene is running. Pause and save a savestate in
   slot 1. Name it in your notes as `match-field`.
4. For the full A5 matrix choose cooperative 2P in the game menu first: P1
   controls field object 0 and P2 controls keeper 10. Capture both roles from
   this single state. Ball proximity alone does not prove keeper ownership.

### Script settings for each capture

Load a wrapper script that configures the passive recorder:

```lua
KUNIO_CAPTURE = {maxInstructions=600000, maxFrames=32, scenario="field-right"}
dofile("E:/kunio-kun/research/mesen/capture.lua")
```

`writeStartSnapshot` and `logInput` stay `true`.

### Procedure per scenario

1. Stop the running script, if any (a savestate load during capture aborts it
   on purpose).
2. Load the savestate, emulation paused.
3. Edit `scenario` in the wrapper, load and start it while still paused.
4. Start holding the scenario's buttons on controller 1, then resume. Exact
   frame timing is not required: the input log records it.
5. The script pauses emulation after 32 frames and closes output files.
   Release the buttons and stop the script normally.
6. Check that `<capture>.csv`, `.start.txt`, `.input.csv`, `.ports.csv` and `.meta.txt`
   exist in `research/traces/`.

| Scenario | Input on controller 1 |
| --- | --- |
| `field-idle` | nothing |
| `field-right`, `field-up-right`, `field-up`, `field-left`, `field-down` | hold that direction |
| `field-a` | tap A once |
| `field-b` | tap B once |
| `field-ab` | press A and B together |
| `field-right-twice` | tap Right, release, tap Right again quickly |
| `keeper-idle`, `keeper-a`, `keeper-b` | from `match-keeper` |

For A5 acceptance use all eight directions and A/B/A+B for both roles, not
only the abbreviated examples above. Operate controller 2 for keeper cases.

### What to send back

Nothing leaves the machine; files stay in ignored `research/traces/`. Tell me
the scenario labels you recorded and anything unexpected (script errors
verbatim, the game not responding to input). Then I run:

```powershell
. ./scripts/Use-LocalDotnet.ps1
dotnet test tests/Nes.Oracle.Tests -c Release --filter OracleReproducesMesenTrace --logger "console;verbosity=detailed"
```

For captures with a snapshot the test requires known RAM/PRG, no learned PRG
windows and no PRG-RAM adoption. With the controller-read sidecar it also
rejects controller adoption. Only PPU/APU may remain unknown. Headless execution
has validated the recorder; GUI visual comparison remains a separate check.
