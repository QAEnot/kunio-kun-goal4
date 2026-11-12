# A5 controlled match captures — 2026-11-11

## Scope and provenance

The experiment uses the real local Mesen 2.1.1 build
`137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1` in `--testRunner` mode. It runs the
unmodified, SHA-256-verified Japanese ROM. Mesen's native CPU/PPU/APU execute
the match; the C# oracle is used only afterward for verification.

The shared cooperative-match state was reached through controller input,
using the private `goal3_playoff.fm2` menu prefix plus Right at frames
660..665 to select cooperative 2P. `a5_prepare.lua` saves at the first mapped
`04:B4C9` entry after kickoff when P1=0 and P2=10. The observed preparation
reached this state at frame 3482. This does not establish FCEUX/Mesen movie
compatibility, identical power-on RAM, or complete match determinism.

State identity: SHA-256
`c48841c6c1be5747aad51504846c5ccf9a1b1ced96e20213eeffbe007c84bd64`.
The initial snapshot confirms screen `$58=0`, field-state bit 0 clear,
`$5D=2`, assignments `$0568..$056B = 0,10,255,255`.
The image was visually inspected: players and ball are on the soccer field.

The 26-case matrix contains idle, all eight directions, A, B, A+B and a
Right double-tap for each of field/P1 and keeper/P2, all from this same state.
Each accepted window spans 32 NES frames. Inputs are scheduled by logical
controller polls rather than wall time; inherited buttons are released first.
Buttons are held for two logical steps; Right taps occur on steps 2 and 5.

## Independent checks

1. `research.tools.a5_report` validates capture completion, ROM/build identity,
   identical starting savestate/RAM, instruction continuity and input coverage.
   It compares the log immediately before `sub_EE06` against the actual RAM
   hold/press bytes at `07:EE05`. A requested input that was not sampled fails.
2. `RomOracleTests.OracleReproducesMesenTrace` loads full initial RAM/PRG and
   verifies instruction transitions and ordered writes. Unknown controller
   reads are supplied by the recorded `.ports.csv` values; they do not permit
   adoption of an incorrect CPU result. RAM/PRG/PRG-RAM/controller adoption and
   learned PRG windows are forbidden. Only PPU/APU may require adoption.
3. `MesenPadReferenceTests` reconstructs full RAM from the initial snapshot
   and writes, executes `ClassicPadRouter.Route` at recorded entries and
   compares every non-stack RAM byte at the real return. Interrupt-overlapped
   calls are counted separately and excluded from this isolated comparison.
4. `MesenMotionReferenceTests` extracts complete integrator calls, verifies
   them continuously to RTS with the CPU oracle and compares them to Core.
   Truncated/interrupted/unrecoverable calls are explicitly excluded.

The detailed private inventory (CSV SHA-256, sample frames, input edges,
action writes, call counts, timer/wind observations) is generated at
`research/traces/a5-report.json`. Oracle reports can be exported through
`KUNIO_A5_REPLAY_REPORT`; motion reports through `KUNIO_MOTION_REPORT`.
Neither private traces nor their RAM/images are committed.

## Acceptance results

All 26 scenarios passed the matrix validator. Each covers frames 3482..3513
from the same initial RAM image; together they contain **7,416,812 exec rows**.

| Check | Result |
| --- | --- |
| CPU transitions compared | 7,416,786 (last exec row of each file has no next snapshot) |
| Verified without unknown reads | 7,411,984 |
| Unknown reads that still matched | 338, PPU only |
| Adopted transitions | 4,464, PPU only |
| Recorded controller reads consumed | 5,856 |
| Mismatches / learned PRG windows | 0 / 0 |
| Full-RAM recorded router calls matching Core | 732; 0 interrupt-overlapped calls |
| Strict integrator references, entire deduplicated corpus | 2,463 / 2,493 entries; 30 excluded by extractor checks |

The integrator total includes the historical 35 calls: A5 contributes 2,428
additional verified calls. Trace SHA-256 deduplication avoids counting identical
idle recordings twice. Exclusions retain their recorded line and reason;
they are not counted as verified or silently accepted.

Release validation: Core **36 passed**, Content **23 passed**, oracle
**76 passed / 1 skipped** (the pre-existing header-only capture), Python
**49 passed**. Build: zero warnings/errors. Without ROM: Core 25 passed / 11
skipped, Content 21 / 2; oracle synthetic tests pass and ROM cases skip.
The original ROM SHA-256 remained unchanged.

No accepted A5 integrator entry has an active action timer or wind gate.
Those branches remain covered by generated ROM comparisons, not this experiment.

## Confirmed findings and limits

Stage B follow-up: [ACTION_DISPATCH.md](ACTION_DISPATCH.md) establishes that
the initial field movement `$8A` rejects early direction requests by priority.
The Right double-tap log therefore proves two sampled presses, not two movement
starts. Held-direction cases reach movement `$20` later in the same window.

- In this cooperative state, P1 directly controls field object 0 and P2
  controls keeper object 10. Ownership is confirmed by assignments and
  successful router calls, not inferred from ball position.
- The minimum-frame wait byte is `$05E6=3` in the initial state and sampled
  steps. NTSC video frequency must not be assumed to equal logical-step
  frequency. This short opening state is not proof for every match mode.
- In the pinned Mesen build, the documented `setInput(input, port)` form
  misroutes P2 to P1 because of argument-stack handling. The version-specific
  workaround is `setInput(input, 0, port)`, verified through sampled game
  bytes and actual serial-port reads. See the pinned source and reproduction
  steps in [MESEN_SETUP_WINDOWS.md](MESEN_SETUP_WINDOWS.md).
- Early demo captures and short input experiments were excluded from the
  accepted matrix and retained under ignored `artifacts/a5/rejected/`.
- Headless execution validates the actual recorder callbacks. GUI menu
  operation and visual callback-to-debugger comparison were not performed.
- Instruction replay still starts each instruction with recorded registers
  and uses observed interrupt entry points. It is not autonomous whole-frame
  emulation, and recorded controller reads are evidence inputs, not a newly
  implemented controller/DPCM device.
- Button-to-action-number parity does not port the action handlers. Names
  and gameplay meaning of individual action numbers, kickoff routing,
  collisions, possession, shots, goals and complete-match scheduling remain
  separate research/implementation tasks.

## Reproduction

Use [MESEN_SETUP_WINDOWS.md](MESEN_SETUP_WINDOWS.md), "Verified automated path",
then run the matrix report and Release tests. Hashes and counts must come
from the completed local runs; do not substitute scenario labels for evidence.
