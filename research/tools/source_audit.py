"""Compare annotated disassembly listing bytes with a private ROM, read-only.

This checks printed bytes, not assembly expressions or comment semantics.
No ROM bytes or extracted assets are emitted.
"""

import argparse
import hashlib
import json
import re
from pathlib import Path

from research.tools.nes_rom import Rom


LISTING_ROW = re.compile(
    r"0x([0-9A-Fa-f]{6})\s+[0-9A-Fa-f]{2}:[0-9A-Fa-f]{4}:\s+"
    r"((?:[0-9A-Fa-f]{2} +)*[0-9A-Fa-f]{2})(?=\s|$)"
)


def audit_listing(source, rom):
    covered = set()
    mismatches = []
    rows = 0
    for line_number, line in enumerate(source.splitlines(), 1):
        match = LISTING_ROW.search(line)
        if not match:
            continue
        rows += 1
        offset = int(match[1], 16)
        expected = bytes.fromhex(match[2])
        if not (rom.prg_offset <= offset and offset + len(expected) <= rom.chr_offset):
            raise ValueError(f"Listing line {line_number} is outside PRG")
        covered.update(range(offset, offset + len(expected)))
        if rom.data[offset:offset + len(expected)] != expected:
            mismatches.append(dict(line=line_number, file_offset=offset))
    if not rows:
        raise ValueError("No annotated listing rows found")
    return dict(rows=rows, covered_bytes=len(covered), mismatches=mismatches), covered


def audit_directory(source_dir, rom):
    paths = sorted(Path(source_dir).glob("bank_*.asm"))
    if not paths:
        raise ValueError("No bank_*.asm files found")
    files = {}
    covered = set()
    for path in paths:
        result, offsets = audit_listing(path.read_text(encoding="utf-8-sig"), rom)
        files[path.name] = result
        covered.update(offsets)
    return dict(rom_sha256=hashlib.sha256(rom.data).hexdigest(), files=files,
                prg_size=rom.prg_size, covered_prg_bytes=len(covered),
                uncovered_prg_bytes=rom.prg_size - len(covered),
                mismatch_rows=sum(len(item["mismatches"]) for item in files.values()),
                scope="Printed listing bytes only; comments and assembly output unverified")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source_dir", type=Path)
    parser.add_argument("rom", type=Path)
    args = parser.parse_args()
    try:
        report = audit_directory(args.source_dir, Rom.read(args.rom))
        print(json.dumps(report, indent=2))
    except (OSError, ValueError) as error:
        parser.exit(2, f"error: {error}\n")
    if report["mismatch_rows"]:
        parser.exit(1)


if __name__ == "__main__":
    main()
