"""Validate E3.1.b's static evidence against the user's private ROM (read-only)."""
from hashlib import sha256
import os
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "research" / "tools"))
from disassemble_6502 import MODE_LENGTHS, OPCODES

rom_path = Path(os.environ.get("KUNIO_ROM", str(ROOT / "research" / "roms" /
    "Kunio-kun no Nekketsu Soccer League (Japan).nes")))
rom = rom_path.read_bytes()
assert sha256(rom).hexdigest() == "39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661"


def read(bank, address):
    base = 0xC000 if bank == 7 else 0x8000
    assert base <= address < base + 0x4000
    return rom[16 + bank * 0x4000 + address - base]


def instruction(bank, address, name, mode, operand=None):
    found_name, found_mode = OPCODES[read(bank, address)]
    assert (found_name, found_mode) == (name, mode), (bank, hex(address), found_name, found_mode)
    size = MODE_LENGTHS[mode]
    actual = sum(read(bank, address + i) << (8 * (i - 1)) for i in range(1, size))
    if operand is not None:
        assert actual == operand, (bank, hex(address), hex(actual), hex(operand))


checks = [
    (5, 0x867F, "STA", "zp", 0x57),
    (5, 0x8684, "STA", "zp", 0x5D),
    (5, 0x8695, "STA", "zp", 0x5D),
    (5, 0x86A7, "STA", "zp", 0x57),
    (5, 0x8859, "STA", "abs", 0x52D),
    (5, 0x8CD1, "STA", "absx", 0x52C),
    (5, 0x9D3F, "STA", "absy", 0x530),
    (5, 0x9D52, "STA", "absx", 0x532),
    (5, 0x86E2, "STA", "absy", 0x5D5),
    (5, 0x86E5, "STA", "absy", 0x650),
    (5, 0x9614, "STA", "abs", 0x5FB),
    (5, 0x9628, "STA", "abs", 0x5FB),
    (5, 0x9642, "STA", "abs", 0x494),
    (5, 0x965C, "STA", "abs", 0x494),
    (5, 0x9672, "STA", "abs", 0x495),
    (5, 0x968A, "STA", "abs", 0x495),
    (5, 0x96A4, "STA", "abs", 0x495),
    (5, 0x97D1, "JSR", "abs", 0xBB47),
    (5, 0x97D4, "JSR", "abs", 0xBB84),
    (5, 0x97D7, "JSR", "abs", 0x800F),
    (5, 0xB3D8, "JSR", "abs", 0xBB47),
    (5, 0x92A7, "JSR", "abs", 0xBB84),
    (5, 0x92AA, "JSR", "abs", 0x800F),
    (5, 0x800F, "LDA", "imm", 0x1F),
    (5, 0xBB63, "JSR", "abs", 0xB9C4),
    (5, 0xBB66, "LDA", "abs", 0x494),
    (5, 0xBB76, "STA", "abs", 0x603),
    (5, 0xBBF8, "STA", "abs", 0x5F2),
    (5, 0xBBFE, "STA", "abs", 0x5F3),
    (5, 0xBC04, "STA", "abs", 0x5F4),
    (5, 0xBC0A, "STA", "abs", 0x5E5),
    (5, 0xBC67, "STA", "absx", 0x650),
    (5, 0xBC93, "STA", "absx", 0x530),
    (2, 0xAC13, "STA", "abs", 0x58B),
    (7, 0xCA18, "STA", "zp", 0x57),
]
for check in checks:
    instruction(*check)

# Check semantic constraints on menu records without emitting extracted tables.
families = [read(5, 0x8687 + 2 * i) for i in range(4)]
assert set(families) == {0x80, 0x40, 0x20, 0x10}
assert all(1 <= read(5, 0x8688 + 2 * i) <= 4 for i in range(4))
assert set(read(5, 0x8698 + i) for i in range(8)) == {1, 2, 3, 4}
assert set(read(5, 0x962E + i) for i in range(4)) == {0, 0x10, 0x40, 0x50}
assert len(set(read(5, 0x8CFE + i) for i in range(6))) == 6
for i in range(16):
    pointer = read(1, 0xBD18 + 2 * i) | (read(1, 0xBD19 + 2 * i) << 8)
    assert 0x8000 <= pointer <= 0xBFFF - 24

print(f"PASS: ROM hash, {len(checks)} instruction anchors, mode/count/wetness/team table constraints")
