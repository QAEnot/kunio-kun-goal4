# ROM research workspace

- `roms/`: private, read-only inputs (ignored).
- `tools/`: Python standard-library analysis tools, independent of game code.
- `tests/`: synthetic fixtures and optional local-ROM regression test.
- `traces/`: private future emulator captures (ignored).
- `ROM_ANALYSIS.md`: confirmed layout and vector evidence.
- `RESEARCH_LOG.md`: findings, limits and next questions.

Python 3.10+; no third-party packages. Run from the repository root:

```powershell
python -m research.tools.nes_rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
python -m research.tools.prg_banks "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
python -m research.tools.prg_banks "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --mode 1 --r6 3 --r7 5 --cpu 0xC123
python -m research.tools.prg_banks "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --bank 15 --offset 0x1FF1 --length 15
python -m unittest discover -s research/tests -v
```

Bank indexes are zero based; integers accept decimal and `0x` notation. Hex
dumps go to the local terminal only. No extraction or ROM modification occurs.
The mapper tool supports standard MMC3 PRG mapping, not mapper emulation,
CHR switching, IRQ timing or arbitrary mapper-4 board variants. It requires
explicit register state for switchable CPU mappings. The header tool reports
layout metadata; it does not validate every NES 2.0 peripheral/reserved field.
