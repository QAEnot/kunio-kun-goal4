# Trace quality — 2026-11-07

Later inventory and IRQ observations: [TRACE_INVENTORY_UPDATE.md](TRACE_INVENTORY_UPDATE.md)
(2026-11-11). The three-input scope below is historical, not the full current folder.

This supersedes the current-file interpretation in TRACE_REVIEW.md (that report
also describes an older, overwritten capture.csv). Originals are unchanged.
CSV line numbers below include the header. Status vocabulary: Confirmed means
observed in these files, Hypothesis is an interpretation, Unknown lacks evidence.

## Inventory (Confirmed)

| Input | Rows | Exec | Writes | Frame range | Distinct sampled frames | MMC3 writes | Proven switch events |
| --- | ---: | ---: | ---: | --- | ---: | ---: | ---: |
| capture-a.csv | 11265 | 10000 | 1265 | 1155–1156 | 2 | 70 | 26 |
| boot.csv | 104513 | 100000 | 4513 | 197–207 | 11 | 219 | 58 |
| reset-473b203e4480.csv | 104714 | 100000 | 4714 | 1–12 | 12 | 9 | 0 |

capture.csv is byte-identical to reset-473b203e4480.csv, not a fourth run.
synthetic-smoke.csv is a synthetic tool fixture, excluded. *-static.json files
are disassembly, not dynamic traces. The former capture.csv with 627 mapper
writes is no longer present; historical results are not counted again.

| Unique input | SHA-256 |
| --- | --- |
| capture-a.csv | `df08c882e886fbba9ba1c057da7d43c37cdbc346d8a6e56842bad120ff6542da` |
| boot.csv | `3e48c7bd9b7613a4fd76c33c45cd87c4db39b93004c868268fd853a080ac0617` |
| reset-473b203e4480.csv | `473b203e4480fd5a6c85391a73fa225a5359c8bbb0d0fb08e8c30f8826b299d1` |

## Validation and limitations

- Confirmed: required CSV columns and ranges validate; files terminate with
  newline; exec IDs are continuous from 1; no frame regressions or mismatched
  write snapshots. This checks recorded continuity, not loss-free instrumentation.
- All three hit round instruction counts consistent with the script limits
  (10000 / 100000 / 100000). Stop reason was not logged. Treat all as truncated
  excerpts, never complete boot/match traces. First/last frames may be partial;
  distinct frames are not a duration measurement. No cycle timestamps exist.
- Confirmed: independently replayed known mapper windows match observed PRG
  offsets in 9247 / 99969 / 100000 exec events respectively, with zero
  contradictions. The other events have unknown window state or execute in RAM;
  they are not automatically malformed. Physical RAM code bytes are not recorded.
- Confirmed: only exec snapshots and CPU write callbacks are captured. RAM
  reads, controller input, screen state, PPU accesses and explicit interrupt
  events were not captured. Do not infer read counts from disassembly operands.
- Confirmed by user: RESET capture used **warm Reset**, not Power Cycle.
  Previous RAM/mapper state is Unknown. Other runs' reset methods are Unknown.
- Unknown: whether any excerpt shows a playable match. Filenames/frame counts
  cannot establish screen state. Coordinate/velocity identification is premature.

## Identity verification

Confirmed local ROM SHA-256:
`39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
Confirmed local Mesen.exe Windows ProductVersion:
`2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1`.
CSV contains neither ROM hash nor running emulator version; no session metadata
was supplied. Thus **session ROM identity and Mesen version remain Unknown**.
Matching observed instructions/mapping supports consistency with the local ROM,
but is not an identity proof. Local executable metadata does not prove which
binary generated the captures.

## Reproduction

From workspace root, use Python 3.10+:

```powershell
python -m research.tools.runtime_report research/traces/reset-473b203e4480.csv --rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --instruction-limit 100000 --output research/traces/reset-473b203e4480.analysis.json
python -m research.tools.runtime_report research/traces/boot.csv --rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --instruction-limit 100000 --compare research/traces/capture-a.csv --output research/traces/boot.analysis.json
python -m research.tools.runtime_report research/traces/capture-a.csv --rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --instruction-limit 10000 --output research/traces/capture-a.analysis.json
```

JSON contains all observed internal-RAM address profiles, adjacency/change
groups, ordered mapper writes, known window changes, PC/call hotspots and line
references. It is smaller than raw CSV and stays in ignored research/traces/. Comparison
uses writes per sampled frame and observed value sets; it does not reconstruct
complete RAM states, align frames or establish input causality. Never merge runs.
