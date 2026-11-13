"""Split Mesen traces into main-loop iterations (logic steps) and list each step's schedule.

A step begins when the main loop reaches 07:C478 (PRG offset 0x1C478). For each
step the tool reports the frames it spans, the number of NMIs serviced, calls to
the RNG 07:EE35 with their return sites, controller polls (07:EDCD) and the
ordered entries of selected match routines with their X register. Entries are
matched on CPU address *and* PRG offset, so bank-switched code is not confused.

Usage: python research/tools/step_schedule.py --rom ROM.nes TRACE.csv [...] [--json OUT] [--show N]
"""
from __future__ import annotations

import argparse
import csv
import json
from pathlib import Path

# CPU address -> (PRG offset, label). Offsets: fixed bank $C000 -> 0x1C000,
# bank 06 $8000 -> 0x18000, bank 04 $8000 -> 0x10000, bank 03 $8000 -> 0x0C000.
ROUTINES = {
    0xC478: (0x1C478, "main"), 0xC506: (0x1C506, "match-screen"),
    0xBD6A: (0x1BD6A, "objects"), 0xBE32: (0x1BE32, "player"),
    0xAA19: (0x1AA19, "AA19"), 0x802D: (0x1802D, "802D"), 0xB2A4: (0x1B2A4, "B2A4"),
    0xEB8C: (0x1EB8C, "EB8C"), 0xAAC8: (0x1AAC8, "AAC8"), 0xAB0B: (0x1AB0B, "AB0B"),
    0x8C9D: (0x18C9D, "8C9D"), 0x9609: (0x19609, "9609"), 0xB8C5: (0x1B8C5, "B8C5"),
    0xB217: (0x1B217, "B217"), 0xAB52: (0x1AB52, "AB52"), 0xD5EF: (0x1D5EF, "D5EF"),
    0xABDE: (0x1ABDE, "ABDE"), 0xABB3: (0x1ABB3, "ABB3"), 0xB4B2: (0x134B2, "B4B2"),
    0xEE35: (0x1EE35, "rng"), 0xEDCD: (0x1EDCD, "pads"), 0xC344: (0x1C344, "far"),
}
VECTORS = {0xFFF1: "nmi", 0xFFF7: "irq"}


def scan(path: Path, prg: bytes) -> list[dict]:
    steps: list[dict] = []
    step = None
    in_irq: list[str] = []
    ending = False
    ram_stack: dict[int, int] = {}
    with path.open(newline="") as f:
        reader = csv.reader(f)
        header = next(reader)
        ix = {k: i for i, k in enumerate(header)}
        for row in reader:
            event = row[ix["event"]]
            if event == "write":
                address = int(row[ix["write_addr"]])
                if 0x100 <= address < 0x200:
                    ram_stack[address] = int(row[ix["write_value"]])
                continue
            if event != "exec":
                continue
            if ending:
                in_irq.pop()
                ending = False
            pc = int(row[ix["pc"]])
            frame = int(row[ix["frame"]])
            offset = row[ix["pc_prg_offset"]]
            offset = int(offset) if offset else -1
            if pc in VECTORS:
                in_irq.append(VECTORS[pc])
                if step is not None:
                    step["interrupts"][VECTORS[pc]] = step["interrupts"].get(VECTORS[pc], 0) + 1
            if in_irq:
                if offset >= 0 and (prg[offset] == 0x40 or (pc == 0xFBDE and prg[offset] == 0x60)):
                    ending = True
                continue
            entry = ROUTINES.get(pc)
            if entry is None or entry[0] != offset:
                continue
            label = entry[1]
            if label == "main":
                step = {"first_frame": frame, "last_frame": frame, "interrupts": {}, "calls": []}
                steps.append(step)
                continue
            if step is None:
                continue
            step["last_frame"] = frame
            x = int(row[ix["x"]])
            if label == "rng":
                sp = int(row[ix["sp"]])
                lo = ram_stack.get(0x100 | ((sp + 1) & 0xFF))
                hi = ram_stack.get(0x100 | ((sp + 2) & 0xFF))
                caller = f"{((lo | hi << 8) - 2) & 0xFFFF:04X}" if lo is not None and hi is not None else "?"
                step["calls"].append(f"rng@{caller}")
            elif label == "far":
                step["calls"].append(f"far{int(row[ix['a']]):02X}")
            elif label in ("player", "AA19", "802D", "B2A4", "EB8C", "AAC8"):
                step["calls"].append(f"{label}:{x:X}")
            else:
                step["calls"].append(label)
    return steps


def summarize(steps: list[dict]) -> dict:
    complete = steps[1:-1]  # first/last may be cut by the capture window
    frames = [s["last_frame"] - s["first_frame"] for s in complete]
    nmis = [s["interrupts"].get("nmi", 0) for s in complete]
    return {"steps": len(steps), "complete": len(complete),
            "nmi_per_step": sorted(set(nmis)), "rng_sites": sorted({c for s in complete for c in s["calls"] if c.startswith("rng")}),
            "pads_per_step": sorted({sum(c == "pads" for c in s["calls"]) for s in complete}),
            "frame_spans": sorted(set(frames))}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--rom", type=Path, required=True)
    parser.add_argument("traces", nargs="+", type=Path)
    parser.add_argument("--json", type=Path)
    parser.add_argument("--show", type=int, default=1)
    args = parser.parse_args()
    rom = args.rom.read_bytes()
    prg = rom[16:16 + rom[4] * 0x4000]
    report = {}
    for path in args.traces:
        steps = scan(path, prg)
        summary = summarize(steps)
        report[path.name] = {"summary": summary, "steps": steps}
        print(f"{path.name}: {summary}")
        for s in steps[1:1 + args.show]:
            print(f"  step frames {s['first_frame']}..{s['last_frame']} {s['interrupts']}: {' '.join(s['calls'])}")
    if args.json:
        args.json.write_text(json.dumps(report, indent=1))


if __name__ == "__main__":
    main()
