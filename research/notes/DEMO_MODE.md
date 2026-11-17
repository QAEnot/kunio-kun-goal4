# Demo / attract mode ? 2026-11-17 (E2.2)

## Evidence and scope

The Japanese ROM SHA-256 is
`39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
Addresses below are source-bank addresses (16 KiB banks, bank 07 fixed at
`$C000-$FFFF`). The private annotated listings were unavailable during this
survey; addresses and control flow were recovered directly with
`python research/tools/asm.py list/word` and independently checked in Mesen.
No ROM, PRG data, RAM dumps or extracted assets are committed.

## Confirmed: entry and flag lifetime

- Main screen `$58=1` calls `07:C25D`, the far-$18 stub. Its far-table entry at
  `07:C3A0` selects bank 02, entry `$8000`; that stub jumps to `02:AA6B`.
- The title dispatcher uses `$59` and the pointer table `02:AA70`. Entry 3 is
  `02:ABDE` (title idle), entry 4 (`02:AA78`) is `02:ABFE` (start attract match).
  `ABDE` calls `AE7C`, whose result distinguishes Start/Select from timeout:
  Start/Select branches to `ABF6` and proceeds towards sub-screen 8; timeout
  starts a fade and advances to sub-screen 4.
- `02:ABFE` sets `$57=1`, `$58=$59=0`, `$0589=0`, `$058A=3`, and
  `$058B=$80`. It chooses team bytes `$052C=$80` and
  `$052D=(RNG & $0F) | $81`, initialises the twelve player-number slots to
  paired numbers 0 through 5, then calls far $2B, $2C and $1F through the
  `02:AA25/AA2A/AA11` stubs. These are initialisation dependencies, not
  evidence that those entire paths already run in Core.
- `$058B` is not an exclusive boolean for attract mode. `02:AC43` sets it to
  `$40` for screen-1 sub-screen 5, or `$80` for the shared sub-screen-8
  initialiser. `02:ACD7..ACD9` clears it before entering screen 2;
  `02:BCC8..BCCA` also writes `$80` in another screen-1 scene. The generic
  clear in `02:AE49` (indirect store at `AE5A`) includes `$058B` and is called
  during title setup (`AA8C`, `AB7B`, `AC46`). The operand search alone does
  not enumerate all possible indirect writes.

## Confirmed: match gate 07:C4DB

`07:C506` tests the sign of `$058B`. For a nonnegative value, it dispatches
normally through the match sub-screen table `07:C51F`. For a negative value,
it first calls `C4DB`; if that call returns normally, the same match dispatch
still occurs. Thus the Core exception in `ClassicMatchStep.MatchScreen`
currently rejects even the demo's non-exiting steps.

`C4DB` checks the freshly polled P1 press byte `$08 & $30` (Start or Select).
A press selects screen-1 sub-screen 8 and leaves the timer unchanged. With no
press, it decrements `$0589` modulo 256; only if the result is zero does it
decrement `$058A`. Only when both resulting bytes are zero does it select
screen-1 sub-screen 5. This is **not** a conventional 16-bit subtraction with
a low-byte borrow: in particular, `(low,high)=(0,3)` takes 768 calls to expire.
All arithmetic must keep this operation order.

Exit stores the selected sub-screen in `$2B`, starts fade-out with `07:D047`,
waits for completion through `07:D062` (which depends on NMI progress), then
sets `$59` from `$2B`, `$4F=$80`, and `$58=1`. `PLA / PLA / RTS` abandons the
caller `C506`, so the old match sub-screen must **not** run after the exit.
`C4DB` does not clear `$058B` itself.

Sound handling already shares this state: `07:C2E4` suppresses all requests
when bit 6 is set; with bit 7 set it suppresses IDs below `$20` but allows the
other request classes. `ClassicSoundEffects.Request` implements this gate.
This observation does not establish autonomous demo parity in Core.

## Independent headless Mesen observations

The read-only probe [probe_demo.lua](../../tasks/E2-coverage/E2.2-demo-mode/probe_demo.lua)
was run from cold boot with the pinned Mesen ProductVersion
`2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1`, using the existing portable
settings in `artifacts/a5/mesen/`. It injects only controller inputs and logs
selected execution/state transitions. No savestate, menu skip, RAM poke or
ROM patch was used. Private outputs are `research/traces/demo-mode/neutral.log`
and `start.log`, with wrapper/stdout/stderr files beside them.

| Scenario | Observed transition / counts |
| --- | --- |
| Neutral pads | Screen 1/sub 3 at frame 238; sub 4 at 1682; screen 0/sub 0 and `$058B=$80` at frame 1683 |
| Neutral demo | 768 calls to `C4DB`, first at frame 1683 and last at 4286; next main-loop boundary frame 4297 is screen 1/sub 5, timer `(0,0)` |
| Start during demo | P1 press `$08=$10` at the 8th gate, frame 1709; next boundary frame 1720 is screen 1/sub 8, timer still `(249,3)` |

Both runs exited successfully (`demo_exit`, process exit 0). Frame numbers
are observations under these portable settings, not a universal timing
specification. Select follows the same ROM mask but was not separately driven.
The normal Mesen startup log reports uninitialised memory reads; no claim of
identical arbitrary power-on RAM or whole-boot determinism is made. Probe
write-callback `pc` fields are the emulator state at callback time (e.g. the
instruction after the store), not a claim about the writing instruction PC.

To reproduce, make a private wrapper that sets `KUNIO_DEMO_PROBE.output` to an
absolute log path, `startToExit` to false/true, and `dofile`s the absolute probe
path. Run the pinned Mesen with `--testRunner --doNotSaveSettings --timeout=180
--debug.scriptWindow.allowIoOsAccess=true <wrapper.lua> <local-ROM>`. Create the
output directory first; the probe stops after demo exit or 12,000 frames.

## MVP decision and remaining questions

The offline MVP described by E3/E4 starts a match from explicit options and
provides four local pads. It does not require reproducing the NES title's
idle attract sequence. **Attract mode is excluded from the offline MVP**, so
no mandatory porting leaves are added. This is a scope decision, not a claim
that negative `$058B` is supported. Core should continue rejecting it clearly
until the demo and title-return paths are implemented and tested.

If title-screen fidelity becomes a requirement, first split the work into:
(1) the gate with an explicit exit outcome plus ROM boundary tests;
(2) title/demo initialisation and return-screen scheduling; (3) complete Mesen
window replay across timeout and Start/Select exits. Only the first of these
can be sized confidently from this survey; NMI fade waits and the wider title
presentation require further decomposition. Do not replace `D062` with an
invented delay or silently skip the title return.

Open verification: Select exit, repeated attract cycles, other demo-related
screen-1 scenes, all initialisation leaves, and autonomous Core replay of an
entire demo. These are outside the completed survey's claims.
