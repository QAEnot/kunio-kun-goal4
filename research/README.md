# ROM research workspace

Reverse-engineering workspace: Python analysis tools, Mesen capture script and
research notes. Production C# code lives in `src/`, C# tests and the 6502/MMC3
test oracle in `tests/` (see the repository [README](../README.md)).

## Layout

| Path | Contents | In Git |
| --- | --- | --- |
| `research/RESEARCH_LOG.md` | Chronological log: findings, evidence, open questions | yes |
| `research/notes/` | Topic notes (index below) | yes |
| `research/tools/` | Python standard-library analysis tools (`python -m research.tools.<name>`) | yes |
| `research/tests/` | Python unit tests with synthetic fixtures; local-ROM tests skip without the ROM | yes |
| `research/mesen/capture.lua` | Mesen 2.1.1 event recorder; writes start snapshot and input log sidecars (stage A5) | yes |
| `research/mesen/a5_prepare.lua`, `a5_scenarios.lua` | Headless cooperative-match preparation and controlled input scenarios | yes |
| `research/roms/` | Private ROM image, read-only | no (only README) |
| `research/traces/` | Private Mesen CSV captures and generated JSON reports | no (only README) |

## Notes index

| Note | Topic |
| --- | --- |
| [ROM_ANALYSIS](notes/ROM_ANALYSIS.md) | ROM identity, header, PRG/CHR layout, vectors |
| [BOOT_ANALYSIS](notes/BOOT_ANALYSIS.md) | Static RESET/NMI/IRQ analysis, mapper-write candidates |
| [DYNAMIC_BOOT_ANALYSIS](notes/DYNAMIC_BOOT_ANALYSIS.md) | Boot sequence as observed in traces |
| [MMC3_RUNTIME](notes/MMC3_RUNTIME.md) | Observed MMC3 bank switching |
| [RAM_MAP](notes/RAM_MAP.md) | Observed RAM writes, confirmed uses and hypotheses |
| [SOURCE_MECHANICS](notes/SOURCE_MECHANICS.md) | Supplied disassembly audit, object fields, motion arithmetic |
| [CONTROL_MODEL](notes/CONTROL_MODEL.md) | Pad assignments and packed per-object control field |
| [CORE_VERIFICATION](notes/CORE_VERIFICATION.md) | Game.Core modules and their differential tests |
| [A5_CONTROLLED_CAPTURES](notes/A5_CONTROLLED_CAPTURES.md) | Controlled field/keeper input recordings, provenance and acceptance checks |
| [ACTION_DISPATCH](notes/ACTION_DISPATCH.md) | Pending action → movement, handler selection, planar speed/friction, B1/B2 limits |
| [GROUND_MOVEMENT](notes/GROUND_MOVEMENT.md) | Complete idle/move handlers, terrain/landing/animation and persistent move/release verification (B2) |
| [KICKOFF_INPUT](notes/KICKOFF_INPUT.md) | Kickoff and four-pad input dispatch, ROM quirks and remaining player/ball action chain (initial B3) |
| [PLAYER_BALL_ACTIONS](notes/PLAYER_BALL_ACTIONS.md) | Player 09/0A handlers, animation F0/F1, sound initialization and persistent player-to-ball-request checks (B3) |
| [BALL_PASS](notes/BALL_PASS.md) | Complete ball-04 launch, target search, integer geometry/arithmetic and retained-state launch check (B3) |
| [STEP_SCHEDULE](notes/STEP_SCHEDULE.md) | Main loop = logic step, sub-screens 1/2, object step order, NMI writes, RNG sites, hybrid replay with Core-owned schedule (B4) |
| [BALL_CONTACT_AND_SHOT](notes/BALL_CONTACT_AND_SHOT.md) | Carried ball, contact search/response and owner transfer, rolling/friction, shot 05 and its bank-04 routines; retained pass and shot captures (B3 complete) |
| [MOTION_REFERENCES](notes/MOTION_REFERENCES.md) | Integrator calls recovered from traces, strict verification |
| [TRACE_FORMAT](notes/TRACE_FORMAT.md) | CSV schema consumed by the tools and the C# oracle |
| [TRACE_QUALITY](notes/TRACE_QUALITY.md) | Quality of the first three captures |
| [TRACE_INVENTORY_UPDATE](notes/TRACE_INVENTORY_UPDATE.md) | Later captures, IRQ entries, replay coverage |
| [TRACE_REVIEW](notes/TRACE_REVIEW.md) | Historical: first captures (one later overwritten) |
| [MESEN_SETUP_WINDOWS](notes/MESEN_SETUP_WINDOWS.md) | Installing Mesen and recording captures on Windows |

## Tool commands

Python 3.10+; no third-party packages. Run from the repository root.
Paths such as `research/traces/reset.csv` below are examples of private files.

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
python -m research.tools.control_writes Kunio-kun_source "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --output research/traces/control-writes.json
python -m research.tools.control_audit Kunio-kun_source "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --output research/traces/control-audit.json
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
[notes/TRACE_FORMAT.md](notes/TRACE_FORMAT.md); it is an analyzer, not an emulator. See
[notes/BOOT_ANALYSIS.md](notes/BOOT_ANALYSIS.md) for static evidence and
[notes/MESEN_SETUP_WINDOWS.md](notes/MESEN_SETUP_WINDOWS.md) for Windows capture steps.

The runtime reporter preserves the existing CSV schema. It counts internal RAM
writes only (mirrors normalized), preserves unknown initial values and reports
known-to-known PRG changes separately from initialization/redundant writes.
`--compare other.csv` compares RAM write profiles, not causally matched states.
`--instruction-limit` is a supplied capture setting, not inferred stop metadata.
Every report is marked partial; no omitted reads or screen state are invented.
Generated JSON is private and ignored under `research/traces/`.

## Supplied disassembly

See [notes/SOURCE_MECHANICS.md](notes/SOURCE_MECHANICS.md) for the ROM identity audit,
recovered movement arithmetic, source-to-MMC3 bank conversion and proposed
Game.Core boundaries. Reproduce the read-only listing check with:

```powershell
python -m research.tools.source_audit Kunio-kun_source "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
```

The check compares printed listing bytes, not assembled output or comments.
Keep the supplied third-party code and assets private under Kunio-kun_source/.
