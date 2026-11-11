# ROM research workspace

- `roms/`: private, read-only inputs (ignored).
- `tools/`: Python standard-library analysis tools, independent of game code.
- `tests/`: synthetic fixtures and optional local-ROM regression test.
- `traces/`: private future emulator captures (ignored).
- `mesen/capture.lua`: source-checked Mesen 2.1.1 event recorder; GUI validation pending.
- `tools/runtime_report.py`: RAM write profiles, quality checks, mapper replay and compact JSON comparison.
- `TRACE_QUALITY.md`, `DYNAMIC_BOOT_ANALYSIS.md`, `MMC3_RUNTIME.md`, `RAM_MAP.md`: dynamic evidence and next movement experiment.
- `ROM_ANALYSIS.md`: confirmed layout and vector evidence.
- `RESEARCH_LOG.md`: findings, limits and next questions.

Python 3.10+; no third-party packages. Run from the repository root:

```powershell
python -m research.tools.nes_rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
python -m research.tools.prg_banks "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
python -m research.tools.prg_banks "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --mode 1 --r6 3 --r7 5 --cpu 0xC123
python -m research.tools.prg_banks "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --bank 15 --offset 0x1FF1 --length 15
python -m research.tools.disassemble_6502 "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --entry 0xFD8F
python -m research.tools.disassemble_6502 "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --resolve 0xC123 --mode 1 --r6 3 --r7 5
python -m research.tools.trace_tools summary research/traces/reset.csv --rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
python -m research.tools.trace_tools diff research/traces/reset-a.csv research/traces/reset-b.csv
python -m research.tools.runtime_report research/traces/reset-473b203e4480.csv --rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --instruction-limit 100000 --output research/traces/reset-473b203e4480.analysis.json
python -m unittest discover -s research/tests -v
```

Bank indexes are zero based; integers accept decimal and `0x` notation. Hex
dumps go to the local terminal only. No extraction or ROM modification occurs.
The mapper tool supports standard MMC3 PRG mapping, not mapper emulation,
CHR switching, IRQ timing or arbitrary mapper-4 board variants. It requires
explicit register state for switchable CPU mappings. The header tool reports
layout metadata; it does not validate every NES 2.0 peripheral/reserved field.

The 6502 tool decodes the NMOS 6502 opcode matrix and addressing modes,
explores both outcomes of conditional branches and only follows ROM addresses
in fixed bank 15. Its `--resolve` mode translates a single address using
explicit MMC3 state. It does not evaluate RAM, registers, indirect jumps or
runtime order. The trace tool consumes the CSV schema in
[TRACE_FORMAT.md](TRACE_FORMAT.md); it is an analyzer, not an emulator. See
[BOOT_ANALYSIS.md](BOOT_ANALYSIS.md) for static evidence and
[MESEN_SETUP_WINDOWS.md](MESEN_SETUP_WINDOWS.md) for Windows capture steps.

The runtime reporter preserves the existing CSV schema. It counts internal RAM
writes only (mirrors normalized), preserves unknown initial values and reports
known-to-known PRG changes separately from initialization/redundant writes.
`--compare other.csv` compares RAM write profiles, not causally matched states.
`--instruction-limit` is a supplied capture setting, not inferred stop metadata.
Every report is marked partial; no omitted reads or screen state are invented.
Generated JSON is private and ignored under `research/traces/`.

## Supplied disassembly

See [SOURCE_MECHANICS.md](SOURCE_MECHANICS.md) for the ROM identity audit,
recovered movement arithmetic, source-to-MMC3 bank conversion and proposed
Game.Core boundaries. Reproduce the read-only listing check with:

```powershell
python -m research.tools.source_audit Kunio-kun_source "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
```

The check compares printed listing bytes, not assembled output or comments.
Keep the supplied third-party code and assets private under Kunio-kun_source/.
