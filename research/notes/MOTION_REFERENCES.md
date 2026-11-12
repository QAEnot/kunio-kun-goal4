# Integrator references recovered from existing Mesen traces

Verified 2026-11-11. Inputs and file SHA-256 identities are listed in
TRACE_INVENTORY_UPDATE.md. This section describes the historical 35-call set.
New controlled headless emulator sessions are documented separately in
[A5_CONTROLLED_CAPTURES.md](A5_CONTROLLED_CAPTURES.md); the extractor now also
processes those files. Its current total is exported through `KUNIO_MOTION_REPORT`.

## Results

35 mapped entries at physical bank 12 / CPU $9B95 / file 0x19BA5 were all
complete, uninterrupted JSR-to-RTS calls with observed caller stack writes
and an after-return CPU snapshot. No entry was excluded from these five files.

| Input | Calls | Object indices (calls per index) | First entry / RTS CSV lines | Instructions, including RTS |
| --- | ---: | --- | --- | ---: |
| capture-20261107-212729.csv | 9 | 0:3, 11:3, 12:3 | 25312 / 25391 | 599 |
| capture-20261107-212837.csv | 3 | 0:1, 11:1, 12:1 | 2412 / 2491 | 199 |
| capture-20261107-212844.csv | 3 | 0:1, 11:1, 12:1 | 3679 / 3758 | 199 |
| capture-20261107-213033.csv | 11 | 4:4, 11:4, 12:3 | 17257 / 17336 | 761 |
| not_move (2).csv | 9 | 2:3, 11:3, 12:3 | 25425 / 25504 | 597 |

Total: **2,355 instructions** verified without adopting intermediate CPU state.
Recorded caller PCs include $8118, $840F, $8753, $8F86 and $9031.
All extracted calls read screen $58=0, action timer $04BD+X=0 and wind gate
$05FC=0. They confirm naturally recorded position/gravity-path transitions
for field/keeper/ball indices, **not active timer or wind branches**. Those
branches currently rely on static analysis plus generated ROM comparisons.
The recordings do not establish which person controlled any observed index.

## Input reconstruction and strict verification

The CSV has no bus-read events or full starting RAM image. The extractor
recovers a sparse entry image as follows:

1. Observed JSR stack writes establish the real return address.
2. For audited LDA instructions, next exec A gives the loaded value.
3. For ADC/SBC, before/after A and incoming carry recover the memory operand
   modulo 256. This is instruction-semantics inference, not a logged RAM read.
4. For RMW, the first bus write supplies the pre-mutation value.
5. Recorded writes advance the local memory view. A value first seen only
   after a write is never promoted to a known entry value. Conflicting evidence,
   missing caller, interruption, mapping/ID gaps or truncation exclude a call.

Each call currently requires 22 or 23 known entry bytes, including two real
stack bytes. Other RAM stays unknown to the strict CPU verifier. Starting
with the single entry register snapshot, it executes through RTS and compares
every next PC/A/X/Y/SP/P snapshot and ordered bus-write list. Unknown reads
fail; mapper learning, DMA adoption and interrupt injection are absent.
Only status bits B/U are excluded from comparisons, consistent with the
existing CPU model's treatment of those pseudo/status bits.

Separately, Core starts from the sparse image with unknown bytes filled once
with $5A and once with $A5. Expected final RAM comes from applying observed
writes to the same entry image. All 2,048 bytes match, including scratch,
untouched bytes and stack. These fill patterns help reveal accidental
dependence on unspecified RAM; they are not proof for every arbitrary input.

`MotionReferenceExtractorTests` uses synthetic programs to check input
reconstruction, arithmetic/RMW ordering, unknown-read rejection, corrupted
intermediate CPU snapshots, truncation, missing caller, interruption and ID gaps.

## Reproduction

```powershell
. ./scripts/Use-LocalDotnet.ps1
$env:KUNIO_MOTION_REPORT = "$PWD/research/traces/motion-references.json"
dotnet test tests/Game.Core.Tests/Game.Core.Tests.csproj -c Release --filter FullyQualifiedName~MesenMotionReferenceTests --logger 'console;verbosity=detailed'
Remove-Item Env:KUNIO_MOTION_REPORT
```

The optional JSON contains file hashes, sparse input values with inference
origins/CSV lines, observed writes, caller/entry/return metadata and verification
results. It contains private trace-derived data and stays in ignored research/traces/.
Normal test runs read CSVs directly, deduplicate them by SHA-256 and log
summaries without writing a report. Tests skip when private inputs are absent.

## Limits and next evidence

These are derived references from existing captures, not independent RAM dumps.
ROM instruction identity is checked locally; session ROM/version provenance
is still not supplied by the CSV. No exact input sequence, scene, full game
state, per-step cadence, interrupt timing or complete match parity follows.
For each next gameplay routine use the same strict call verification where
possible; obtain targeted RAM snapshots for inputs that cannot be recovered.
