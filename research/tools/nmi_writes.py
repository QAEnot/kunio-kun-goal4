"""Inventory internal-RAM writes performed inside NMI/IRQ handlers in Mesen traces.

An interrupt starts at the vector stub row (PC $FFF1 for NMI, $FFF7 for IRQ in
this ROM's fixed bank) and ends after its RTI (opcode read from the local ROM at
the row's PRG offset) or after the RTS at 07:FBDE that ends the stack-unwinding
NMI variant used while the main loop waits. Writes in between are attributed to
the interrupt. Output: per-address write counts and writer PCs, plus the
main-loop range they fall in, so that the match step can be checked for NMI
dependencies.

Usage: python research/tools/nmi_writes.py --rom ROM.nes TRACE.csv [...] [--json OUT]
"""
from __future__ import annotations

import argparse
import csv
import json
from collections import Counter, defaultdict
from pathlib import Path

VECTORS = {0xFFF1: "nmi", 0xFFF7: "irq"}


def scan(path: Path, prg: bytes) -> dict:
    writes: dict[int, Counter] = defaultdict(Counter)
    entries = Counter()
    stack: list[str] = []
    ending = False
    with path.open(newline="") as f:
        reader = csv.reader(f)
        header = next(reader)
        ix = {k: i for i, k in enumerate(header)}
        for row in reader:
            event = row[ix["event"]]
            if event == "exec":
                if ending:
                    stack.pop()
                    ending = False
                pc = int(row[ix["pc"]])
                if pc in VECTORS:
                    stack.append(VECTORS[pc])
                    entries[VECTORS[pc]] += 1
                if stack:
                    offset = row[ix["pc_prg_offset"]]
                    opcode = prg[int(offset)] if offset else None
                    if opcode == 0x40 or (pc == 0xFBDE and opcode == 0x60):
                        ending = True  # writes of this row still belong to the handler
            elif event == "write" and stack:
                address = int(row[ix["write_addr"]])
                if address < 0x2000:
                    pc = int(row[ix["pc"]])
                    writes[address & 0x7FF][f"{stack[-1]}:{pc:04X}"] += 1
    return {"entries": dict(entries),
            "writes": {f"{a:04X}": dict(c) for a, c in sorted(writes.items())}}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--rom", type=Path, required=True)
    parser.add_argument("traces", nargs="+", type=Path)
    parser.add_argument("--json", type=Path)
    args = parser.parse_args()
    total: dict[str, Counter] = defaultdict(Counter)
    report = {}
    rom = args.rom.read_bytes()
    prg_size = rom[4] * 0x4000
    prg = rom[16:16 + prg_size]
    for path in args.traces:
        result = scan(path, prg)
        report[path.name] = result
        for a, c in result["writes"].items():
            total[a].update(c)
        print(f"{path.name}: {result['entries']}, {len(result['writes'])} RAM addresses written in interrupts")
    for a in sorted(total):
        if int(a, 16) >= 0x100 and int(a, 16) < 0x200:
            continue
        pcs = ", ".join(f"{k}x{v}" for k, v in total[a].most_common(4))
        print(f"  ${a}: {sum(total[a].values())} writes  [{pcs}]")
    if args.json:
        args.json.write_text(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
