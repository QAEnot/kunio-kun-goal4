"""Inventory direct control-field references in ROM-matched annotated listings.

Outputs addresses and mechanical usage hints, never source text or ROM bytes.
Indirect addressing and indexed access from other bases are explicitly outside
the direct inventory; hints do not establish human/AI ownership semantics.
"""

import argparse
from collections import Counter
import json
from pathlib import Path
import re

from .disassemble_6502 import OPCODES, WRITE_MNEMONICS
from .nes_rom import Rom
from .source_audit import LISTING_ROW, audit_directory


FIELDS = {"position_control": (0x650, 0x65B), "control_assignment": (0x568, 0x56B)}
READ_MODIFY_WRITE = {"ASL", "LSR", "ROL", "ROR", "INC", "DEC", "SLO", "RLA", "SRE", "RRA", "DCP", "ISC"}


def listing_instructions(source, filename="synthetic.asm"):
    """Decode printed instruction rows of a ROM-matched listing (data rows excluded)."""
    instructions = []
    for line_number, line in enumerate(source.splitlines(), 1):
        match = LISTING_ROW.search(line)
        if not match:
            continue
        raw = bytes.fromhex(match[2])
        mnemonic, mode = OPCODES[raw[0]]
        printed = line[match.end():].strip().split()
        if not printed or printed[0] != mnemonic:
            continue  # Data annotations must not become instruction references.
        location = re.search(r"0x[0-9A-Fa-f]{6}\s+([0-9A-Fa-f]{2}):([0-9A-Fa-f]{4}):", line)
        offset = int(match[1], 16)
        instructions.append(dict(source=filename, source_line=line_number,
                                 source_bank=int(location[1], 16), pc=int(location[2], 16),
                                 file_offset=offset, physical_bank=(offset - 0x10) // 0x2000,
                                 mnemonic=mnemonic, mode=mode, raw=raw))
    return instructions


def inventory_listing(source, filename="synthetic.asm", fields=None):
    fields = FIELDS if fields is None else fields
    instructions = listing_instructions(source, filename)
    indirect = sum(ins["mode"] in {"indx", "indy", "ind"} for ins in instructions)

    references = []
    for index, ins in enumerate(instructions):
        raw = ins["raw"]
        if ins["mode"] not in {"abs", "absx", "absy"} or len(raw) != 3:
            continue
        if ins["mnemonic"] in {"JMP", "JSR"}:
            continue
        address = raw[1] | raw[2] << 8
        if address >= 0x2000:
            continue
        normalized = address & 0x7FF
        field = next((name for name, (start, end) in fields.items() if start <= normalized <= end), None)
        if field is None:
            continue
        next_ins = instructions[index + 1] if index + 1 < len(instructions) else None
        # Hints are local facts; do not follow branches or infer flag meaning.
        hint = "unclassified"
        access = "read"
        if ins["mnemonic"] in WRITE_MNEMONICS:
            access = "read_write" if ins["mnemonic"] in READ_MODIFY_WRITE else "write"
            hint = "mutation"
        elif next_ins and next_ins["file_offset"] == ins["file_offset"] + len(raw):
            nr = next_ins["raw"]
            if next_ins["mnemonic"] in {"BMI", "BPL"}:
                hint = "sign_branch"
            elif next_ins["mnemonic"] == "AND" and next_ins["mode"] == "imm":
                hint = f"mask_{nr[1]:02X}"
        references.append({key: value for key, value in ins.items() if key != "raw"} |
                          dict(field=field, bus_base=address, normalized_base=normalized,
                               access=access, hint=hint))
    return references, indirect


def audit_controls(source_dir, rom):
    identity = audit_directory(source_dir, rom)
    if identity["mismatch_rows"]:
        raise ValueError("Source listing does not match ROM")
    references = []
    indirect = 0
    for path in sorted(Path(source_dir).glob("bank_*.asm")):
        refs, count = inventory_listing(path.read_text(encoding="utf-8-sig"), path.name)
        references.extend(refs)
        indirect += count
    return dict(rom_sha256=identity["rom_sha256"], references=references,
                counts=dict(Counter(f'{r["field"]}:{r["access"]}' for r in references)),
                indirect_instruction_sites_not_resolved=indirect,
                scope="Direct decoded RAM bases only; indexed bounds, indirect accesses and symbol aliases are not proved complete. Hints are syntactic, not semantic classifications.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source_dir", type=Path)
    parser.add_argument("rom", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    try:
        report = audit_controls(args.source_dir, Rom.read(args.rom))
        args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
        print(json.dumps({key: value for key, value in report.items() if key != "references"}, indent=2))
    except (OSError, ValueError) as error:
        parser.exit(2, f"error: {error}\n")


if __name__ == "__main__":
    main()
