# Research log

## 2026-11-11 — Control model, main loop and RNG (static source review)

- Read-only review of `Kunio-kun_source/` (bank_ram.inc, banks 00/03/05/FF).
  No ROM, trace or source changes; nothing executed. Details and addresses in
  `docs/PORTING_PLAN.md` §1.2.
- Confirmed (static): team = object index AND 1 (loop `00:BC68`, file
  0x003C78). `$0650..$065B` bit 7 = human-controlled, copied per team from
  `$052C+team` bit 7. `$0568..$056B` = object controlled by each of 4 pads
  ($FF none), initialised from `tbl_BDB9` (file 0x003DC9).
- Confirmed (static): pads read via `$4016/$4017` bits 0 and 1 (Famicom-style
  4 players), repeated until two equal reads (`sub_EDCD`, file 0x01EDDD).
- Confirmed (static): main loop `07:C478` runs one logic step per iteration,
  then waits until NMI counter `$51` reaches `$05E6`. Lag delays steps but
  does not change step results. `$51`-dependent branch in `sub_EFAD` is
  reached from NMI (PPU upload scheduling).
- Confirmed (static): RNG `sub_EE35` (file 0x01EE45), 16-bit shift register
  at `$45..$46`, feedback = bit1($45) XOR bit1($46), ROR through both bytes.
  Called once per main-loop iteration plus `06:AED8`, `06:BEC1`, `07:D71A`.
  RESET seeds it from uninitialised RAM OR $25 (`07:FDEB..FE0B`).
- Hypotheses: in-match `$05E6` value is 1; no RNG call from NMI; meaning of
  each of ~25 reads of `$0650+X` (per-player vs per-team human check).
- Next: differential tests for `sub_EE35` and `sub_9B95` once the oracle
  exists; classify all control-flag reads (planned `CONTROL_MODEL.md`).

## 2026-11-07 — Task 3: dynamic evidence and initial RAM map

- Read project instructions and existing research documentation. Analyzed three
  unique captures; capture.csv duplicates the preserved warm-reset file. No
  original trace or ROM was modified. Historical overwritten trace is excluded.
- Added tools/runtime_report.py, preserving existing CSV compatibility:
  internal-RAM write/change/value/frame statistics, mirror normalization,
  adjacency/change groups, physical-writer evidence, partial mapper replay,
  known-window switch counts, execution/call hotspots and profile comparisons.
  JSON reports exported under ignored traces/. No RAM reads were inferred.
- Added TRACE_QUALITY.md, DYNAMIC_BOOT_ANALYSIS.md, MMC3_RUNTIME.md, RAM_MAP.md.
  Confirmed $FE0D->$C3D4 reaches bank 14/file 0x1C3E4 in the warm reset.
  Initialization NMI uses the observed stack-unwind/RTS path; recurring NMI in
  boot.csv reaches INC $51 and RTI. No IRQ entry in supplied intervals.
- Confirmed 26/58/0 known-to-known PRG window switch events in capture-a,
  boot and warm-reset captures, versus 70/219/9 mapper writes. Initial unknown
  bank assignments and redundant writes are not counted as proven switches.
- RAM map documents confirmed byte uses and separate hypotheses (e.g. $51
  synchronization), with CSV lines, PCs and physical source offsets. Player/
  ball position and velocity remain Unknown; playable-match state is unrecorded.
- Local ROM hash and Mesen 2.1.1 metadata rechecked. Capture-session identity
  cannot be proven without metadata. All files remain partial/limit-sized.
- Recorder now uses unique filenames, optional short frame windows and stop
  metadata. These incremental Lua changes are source-reviewed but not GUI-run;
  existing valid captures validate the prior schema, not the new lifecycle.
- Next experiment: 8-frame idle/direction samples from a common match state,
  then controlled ball idle/kick samples; only shortlisted addresses need
  targeted watchpoints. Detailed steps and evidence requirements in RAM_MAP.md.
- Final validation: all 33 tests passed (Python 3.14.2), including 9 new
  quality/statistics regressions beyond the previous 24. End-to-end report
  export ran on all three unique traces, including cross-state comparison;
  no continuity issues or mapper contradictions were reported. Local ROM
  SHA-256 remains 39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661.

## 2026-11-07 — RESET successfully captured

- New capture.csv SHA-256:
  `473b203e4480fd5a6c85391a73fa225a5359c8bbb0d0fb08e8c30f8826b299d1`.
  It replaces the previously reviewed capture.csv. capture-a.csv is unchanged.
- Preserved a byte-identical private copy as traces/reset-473b203e4480.csv.
- Confirmed CSV validation: 100000 exec events, 4714 writes, frames 1–12.
  Lines 2–3 record $FFF4 -> $FD8F, bank 15, file 0x20004 -> 0x1FD9F.
  RESET is now present. The user subsequently confirmed using Reset (warm
  reset), not Power Cycle. Pre-reset RAM/mapper state and other session
  settings remain Unknown; this capture is not evidence of cold boot defaults.
- Nine mapper writes observed. Lines 99645/99651/99656/99660 record
  $8000=7, $8001=13, $8000=6, $8001=12 at PCs
  $EEDC/$EEE6/$EEEE/$EEF5 (bank 15; file offsets documented in TRACE_REVIEW).
  Line 99673: PC $FDE8, bank 15/file 0x1FDF8, $A000=0.
- Line 100820 reaches CPU $C3D4 with mode=0, R6=12, R7=13;
  observed PRG offset 115668 = 0x1C3D4, physical bank 14 / offset 0x03D4,
  whole-file offset 0x1C3E4. This resolves the previously unknown static edge
  for this particular run. One NMI entry, no IRQ entry observed.
- boot.csv is a different runtime excerpt (frames 197–207), despite its name;
  it has no RESET entry. No trace originals were renamed or modified.
- Checks: all three supplied CSV files passed read_trace validation. No code
  changes or new gameplay conclusions. Next: analyze the preserved RESET
  sequence; request reset method/settings before making reproducibility claims.

## 2026-11-07 — First user Mesen captures

- Reviewed private capture-a.csv (10000 exec, frames 1155–1156) and capture.csv
  (100000 exec, frames 2517–2528); originals preserved.
- Confirmed format/ID/frame continuity, write snapshot consistency and mapping
  agreement for all complete ROM-space mapper snapshots. Found 1 / 11 NMI
  entry routes, 70 / 627 mapper writes; no RESET or IRQ entry in either file.
- These are usable runtime excerpts, not cold boot recordings. Capture metadata
  remains missing. Detailed line references, hashes, limits and recapture steps
  are in TRACE_REVIEW.md. No gameplay interpretations were introduced.

## 2026-11-07 — Initial ROM inspection

- Initial workspace contained only root AGENTS.md and the private ROM.
  There was no Git repository (`git status` reported this); Git was not initialized.
- Added read-only header/layout/hash tooling and a standard MMC3 physical-bank
  viewer with explicit register-state address translation.
- Confirmed NES 2.0, mapper 4/submapper 0, 128 KiB PRG + 128 KiB CHR,
  exact file length, and fixed-bank vector entries. See ROM_ANALYSIS.md for
  identity, offsets, derivations and reproduction commands.
- Manually inspected the three absolute JMP entry stubs in the local viewer.
- Automated validation: `python -m unittest discover -s research/tests -v`.
  Result: all 8 tests passed on Python 3.14.2, including local ROM SHA-256,
  vectors and JMP targets. Fixtures are synthetic; the private ROM identity
  test skips when absent. CLI mapping smoke check: mode 1, R6=3, R7=5 maps
  CPU $C123 to file 0x6133. Final ROM hash matched the initial hash.
- Unresolved: actual mapper register initialization, board revision, handler
  behavior, RAM layout and game algorithms. Header metadata alone cannot
  establish these. No gameplay hypotheses were introduced.
- Recommended next experiment: capture RESET and initial mapper writes in
  Mesen, then NMI/IRQ traces under documented execution conditions.

## 2026-11-07 - Static boot analysis and Mesen preparation

- Added `tools/disassemble_6502.py`: NMOS 6502 opcode/address-mode decoding,
  explicit MMC3 CPU-to-file mapping, conservative fixed-bank control-flow
  traversal, and direct/uncertain mapper-write candidate reporting.
- Added `tools/trace_tools.py`: normalized CSV validation, PC-to-PRG mapping,
  MMC3 write summaries, and ordered row/field comparison.
- Confirmed entry bytes from bank 15: RESET `$FD8F` at file `0x1FD9F` begins
  `78 D8 A9 08 8D 00 20`; NMI `$FBBB` at `0x1FBCB`; IRQ `$FCD9` at `0x1FCE9`.
  The vector targets and JMP stubs are detailed in BOOT_ANALYSIS.md.
- Static graph traversal found store instruction sites for `$8000/$8001`,
  `$A000`, `$C000/$C001` and `$E000/$E001`. The bytes confirm candidate
  instructions only; actual execution, values and ordering require Mesen
  traces. Switchable-window edges remain unresolved without mapper state.
- Corrected incomplete initial availability note: Mesen exists in workspace
  `Mesen2/Mesen.exe`, Windows metadata 2.1.1, commit
  `137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1`. API documentation and source
  at this commit were inspected. Added `mesen/capture.lua` with exec snapshots,
  ordered write events, observed PRG offsets and unknown-initial-state tracking.
  Script GUI execution remains untested; manual validation steps are documented.
- Fixed opcode $0C (unofficial absolute NOP), decoded operands across known
  bank boundaries, and added explicit failure when graph traversal hits its limit.
- Expanded CSV handling for separate write events, observed physical mapping,
  malformed-row validation and event-aware comparisons. Full tests and CLI
  results are recorded below after final verification.
- Next: capture cold RESET, natural NMI and any naturally observed IRQ in
  Mesen2; send the CSV traces and metadata listed in MESEN_SETUP_WINDOWS.md.
- Final validation: all 24 tests passed on Python 3.14.2. End-to-end static
  graph generation completed for all three roots; CPU $C123 translated to
  bank 3 / file 0x6133 under mode 1, R6=3, R7=5. Synthetic CSV summary and
  self-diff CLI checks passed (zero differences). These are tool checks, not
  Mesen execution traces. Final ROM SHA-256 remained
  `39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.

## 2026-11-08 - Supplied disassembly review

- Added SOURCE_MECHANICS.md and read-only tools/source_audit.py with synthetic
  tests. Updated RAM_MAP.md, MESEN_SETUP_WINDOWS.md and README.md to target
  recovered movement code rather than requiring blind coordinate discovery.
- All 88,079 printed listing rows match the existing ROM hash; coverage is
  128,909 / 131,072 PRG bytes, with 2,163 bytes not checked. No assembly or
  supplied executable was run. Comments and build output remain unverified.
- Confirmed static 24-bit position integration with signed 16-bit velocity,
  screen/index gates and vertical update before conditional gravity subtraction.
  Source 16 KiB bank 06 maps to physical MMC3 banks 12/13.
- Added private-input ignore rule for supplied third-party sources/assets.
- Validation: all 36 Python tests passed, including three synthetic source-audit
  tests; local-ROM listing audit reported zero mismatches. ROM remained unchanged.
- Open: runtime slot/team ownership, calls per frame, caller transitions, wind
  gates, collision/landing and content table domains. No new Mesen trace exists.
- Next: capture pre/post sub_9B95 for a player and ball, then implement the
  isolated fixed-point primitive in Game.Core against emulator reference cases.
