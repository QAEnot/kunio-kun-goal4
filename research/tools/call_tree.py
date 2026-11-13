"""Dynamic call tree of one far-call entry (07:C344 with a given A) across Mesen traces.

Every JSR executed inside the selected far calls (outside interrupts) is recorded as
caller -> callee with counts; each callee also gets its exclusive instruction count and
the set of unique PRG offsets it executed. The output lists callees bottom-up (leaves
first), which is the porting order for differential verification.

Usage: python research/tools/call_tree.py --rom ROM.nes --far 0 TRACE.csv [...] [--json OUT]
"""
from __future__ import annotations

import argparse
import csv
import json
from collections import Counter, defaultdict
from pathlib import Path


def label(offset: int, pc: int) -> str:
    bank = offset // 0x4000 if offset < 0x1C000 else 7
    return f"{bank:02X}:{pc:04X}"


def scan(path: Path, prg: bytes, far: int, edges: Counter, own: Counter, unique: dict) -> int:
    calls = 0
    depth = 0
    ending = False
    stack_ram: dict[int, int] = {}
    frames: list[tuple[str, int, int]] = []  # (routine, return pc, return sp)
    pending_jsr = False
    with path.open(newline="") as f:
        reader = csv.reader(f)
        ix = {k: i for i, k in enumerate(next(reader))}
        for row in reader:
            event = row[ix["event"]]
            if event == "write":
                a = int(row[ix["write_addr"]])
                if 0x100 <= a < 0x200:
                    stack_ram[a] = int(row[ix["write_value"]])
                continue
            if event != "exec":
                continue
            if ending:
                depth -= 1
                ending = False
            pc = int(row[ix["pc"]])
            sp = int(row[ix["sp"]])
            off = int(row[ix["pc_prg_offset"]]) if row[ix["pc_prg_offset"]] else -1
            if pc in (0xFFF1, 0xFFF7):
                depth += 1
            if depth:
                if off >= 0 and (prg[off] == 0x40 or (pc == 0xFBDE and prg[off] == 0x60)):
                    ending = True
                continue
            while frames and pc == frames[-1][1] and sp == frames[-1][2]:
                frames.pop()
            if not frames:
                pending_jsr = False
                if pc == 0xC344 and off == 0x1C344 and int(row[ix["a"]]) == far:
                    ret = (stack_ram.get(0x100 | ((sp + 1) & 0xFF), 0) | stack_ram.get(0x100 | ((sp + 2) & 0xFF), 0) << 8) + 1
                    frames.append((f"far{far:02X}", ret & 0xFFFF, (sp + 2) & 0xFF))
                    calls += 1
                continue
            if pending_jsr:
                name = label(off, pc)
                edges[(frames[-1][0], name)] += 1
                ret = (stack_ram.get(0x100 | ((sp + 1) & 0xFF), 0) | stack_ram.get(0x100 | ((sp + 2) & 0xFF), 0) << 8) + 1
                frames.append((name, ret & 0xFFFF, (sp + 2) & 0xFF))
                pending_jsr = False
            own[frames[-1][0]] += 1
            unique.setdefault(frames[-1][0], set()).add(off)
            if off >= 0 and prg[off] == 0x20:
                pending_jsr = True
    return calls


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--rom", type=Path, required=True)
    parser.add_argument("--far", type=lambda s: int(s, 0), required=True)
    parser.add_argument("traces", nargs="+", type=Path)
    parser.add_argument("--json", type=Path)
    args = parser.parse_args()
    rom = args.rom.read_bytes()
    prg = rom[16:16 + rom[4] * 0x4000]
    edges: Counter = Counter()
    own: Counter = Counter()
    unique: dict = {}
    calls = sum(scan(p, prg, args.far, edges, own, unique) for p in args.traces)
    children = defaultdict(set)
    for (a, b) in edges:
        children[a].add(b)
    order, seen = [], set()

    def visit(n: str) -> None:
        if n in seen:
            return
        seen.add(n)
        for c in sorted(children[n]):
            visit(c)
        order.append(n)

    visit(f"far{args.far:02X}")
    print(f"far ${args.far:02X}: {calls} calls, {len(order) - 1} distinct callees")
    for n in order:
        kids = " ".join(sorted(children[n]))
        print(f"  {n}: {len(unique.get(n, ()))} unique / {own[n]} executed; calls: {kids}")
    if args.json:
        args.json.write_text(json.dumps({"calls": calls, "order": order,
                                         "edges": {f"{a}>{b}": c for (a, b), c in edges.items()},
                                         "unique": {k: len(v) for k, v in unique.items()}}, indent=1))


if __name__ == "__main__":
    main()
