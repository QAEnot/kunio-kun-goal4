"""Check startup ROM anchors and reconstruct all private probe RAM boundaries.

python .../verify_start.py --probes default-b default-c --report <private-json>
No ROM bytes, snapshots or extracted assets are emitted by this checker.
"""
import argparse
import csv
import hashlib
import json
import os
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "research" / "tools"))
from disassemble_6502 import MODE_LENGTHS, OPCODES


def ranges(values):
    runs = []
    for value in sorted(set(values)):
        if runs and value == runs[-1][1] + 1:
            runs[-1][1] = value
        else:
            runs.append([value, value])
    return " ".join(f"${a:04X}" if a == b else f"${a:04X}-${b:04X}" for a, b in runs)


def check_rom():
    path = Path(os.environ.get("KUNIO_ROM", str(ROOT / "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes")))
    rom = path.read_bytes()
    assert hashlib.sha256(rom).hexdigest() == "39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661"
    anchors = [
        (5,0x9277,"JSR","abs",0xC044), (5,0x927A,"JSR","abs",0xC04A),
        (5,0x929B,"JSR","abs",0xC07D), (7,0xC07D,"JMP","abs",0xC335),
        (7,0xC33E,"JSR","abs",0xAE83), (0,0xAE83,"JMP","abs",0xBF06),
        (5,0x92A0,"STA","abs",0x5CC), (5,0x92A3,"STA","zp",0x58),
        (5,0x92A5,"STA","zp",0x59), (5,0x92A7,"JSR","abs",0xBB84),
        (5,0x92AA,"JSR","abs",0x800F), (5,0x800F,"LDA","imm",0x1F),
        (5,0xB3D8,"JSR","abs",0xBB47), (5,0xBB63,"JSR","abs",0xB9C4),
        (5,0xBB76,"STA","abs",0x603), (5,0xBB4C,"STA","abs",0x52E),
        (5,0xBB4F,"STA","abs",0x52F), (5,0xBB52,"STA","abs",0x559),
        (5,0x86BD,"STA","absy",0x532), (5,0x86C1,"STA","absy",0x532),
        (5,0x86D2,"STY","abs",0x53A), (5,0x86D6,"STY","abs",0x538),
        (5,0x86E2,"STA","absy",0x5D5), (5,0x86E5,"STA","absy",0x650),
        (5,0x97D1,"JSR","abs",0xBB47), (5,0x97D4,"JSR","abs",0xBB84),
        (5,0x97D7,"JSR","abs",0x800F), (5,0x97E0,"STA","abs",0x55A),
        (7,0xC478,"LDA","imm",0), (7,0xC47A,"STA","zp",0x51),
        (7,0xFE04,"STA","absx",0x45), (7,0xFE02,"ORA","imm",0x25),
        (5,0xBA60,"LDA","abs",0xC005), (7,0xC005,"JMP","abs",0xEE35),
        (5,0x9093,"JMP","abs",0x90A9), (5,0x90C3,"JSR","abs",0x8014),
    ]
    for bank, pc, name, mode, operand in anchors:
        offset = 16 + bank * 0x4000 + pc - (0xC000 if bank == 7 else 0x8000)
        assert OPCODES[rom[offset]] == (name, mode), (bank, hex(pc), OPCODES[rom[offset]])
        n = MODE_LENGTHS[mode]
        assert int.from_bytes(rom[offset + 1:offset + n], "little") == operand, (bank, hex(pc))
    print(f"PASS: private ROM hash and {len(anchors)} startup instruction anchors")


def read_boundaries(path):
    entries = []
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        key, value = line.split("=", 1)
        assert key != "failed", value
        if key == "boundary":
            entries.append({"boundary": value})
        elif key == "ram":
            entries[-1][key] = bytes.fromhex(value)
            assert len(entries[-1][key]) == 0x800
        else:
            entries[-1][key] = int(value)
    return entries


def check_probe(folder, stem):
    entries = read_boundaries(folder / (stem + ".boundaries.txt"))
    rows = list(csv.DictReader((folder / (stem + ".writes.csv")).open(encoding="utf-8")))
    first = next(i for i, e in enumerate(entries) if e["boundary"] == "menu-selection")
    armed = entries[first:]
    assert armed[0]["write_count"] == 0
    expected_order = ["menu-selection", "selection-fade", "start-selection", "condition-wrapper", "conditions",
                      "conditions-return", "field-caller", "field-control", "stats-caller", "team-stats", "stats-return",
                      "menu-display-tail", "menu-display-return", "menu-dispatch-return", "main-menu-return",
                      "screen-0/0", "first-kickoff-entry"]
    assert [e["boundary"] for e in armed] == expected_order
    ram = bytearray(armed[0]["ram"])
    written, consumed, stages = set(), 0, []
    for entry in armed:
        stage = set()
        assert consumed <= entry["write_count"] <= len(rows)
        for row in rows[consumed:entry["write_count"]]:
            a, v = int(row["address"]), int(row["value"])
            assert 0 <= a < 0x800 and 0 <= v < 256
            ram[a] = v
            written.add(a); stage.add(a)
        consumed = entry["write_count"]
        assert bytes(ram) == entry["ram"], f"RAM write reconstruction: {stem}/{entry['boundary']}"
        stages.append({"boundary": entry["boundary"], "frame": entry["frame"], "written_since_previous": ranges(stage)})
    assert consumed == len(rows) and ram[0x58] == ram[0x59] == 0 and ram[0x58B] < 0x80
    report = {"stem": stem, "stages": stages, "writes": len(rows), "written_addresses": len(written),
              "all_written": ranges(written), "inherited_nonzero": ranges(a for a in range(0x800) if a not in written and ram[a]),
              "end_ram_sha256": hashlib.sha256(ram).hexdigest()}
    print(f"PASS: {stem}: {len(rows)} RAM writes reconstruct {len(armed)} full-RAM boundaries; {len(written)} distinct bytes; first kickoff frame {armed[-1]['frame']}")
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--probes", nargs="*", default=[])
    parser.add_argument("--folder", type=Path, default=ROOT / "research/traces/start-survey")
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    check_rom()
    reports = [check_probe(args.folder, stem) for stem in args.probes]
    if len(reports) > 1:
        assert len({r["end_ram_sha256"] for r in reports}) == 1, "Repeated default cold boots differ"
        print("PASS: repeated menu-only cold boots produce identical complete 2 KiB kickoff-entry RAM")
    if args.report:
        args.report.write_text(json.dumps(reports, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
