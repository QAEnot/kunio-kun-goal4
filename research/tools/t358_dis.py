"""Disassembler for the T358 hack's extended 6502 (research/notes/T358.md, E12.f).

Usage: python research/tools/t358_dis.py <rom> <banks 8000,A000,C000,E000 hex> <start hex> [count]
Banks are 8 KiB PRG bank numbers; $6000-$7FFF is bank 61 (copied at boot).
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from disassemble_6502 import OPCODES, MODE_LENGTHS  # noqa: E402

EXT = {
    0x02: ("TAZ", "imp"), 0x12: ("TZA", "imp"), 0x80: ("PHZ", "imp"),
    0x1A: ("PLZ", "imp"), 0x3A: ("PLZ", "imp"), 0x5A: ("PLZ", "imp"), 0x7A: ("PLZ", "imp"),
    0xDA: ("INZ", "imp"), 0xFA: ("INZ", "imp"), 0xFB: ("DEZ", "imp"),
    0xA3: ("LDZ", "imm"), 0xA7: ("LDZ", "zp"), 0xAB: ("LDZ", "zpx"), 0xAF: ("LDZ", "zpy"),
    0x22: ("LDZ", "abs"), 0xB2: ("LDZ", "absx"), 0xB3: ("LDZ", "absy"),
    0x82: ("STZ", "zp"), 0x83: ("STZ", "zpx"), 0x8F: ("STZ", "zpy"),
    0x62: ("STZ", "abs"), 0x72: ("STZ", "abs"), 0x92: ("STZ", "abs"), 0x93: ("STZ", "absx"), 0x97: ("STZ", "absy"),
    0xB7: ("LDA", "zpz"), 0xBF: ("LDX", "zpz"), 0x42: ("LDY", "zpz"),
    0x87: ("STA", "zpz"), 0x89: ("STX", "zpz"), 0x8B: ("STY", "zpz"),
    0xBB: ("LDA", "absz"), 0x32: ("LDX", "absz"), 0x52: ("LDY", "absz"),
    0x9B: ("STA", "absz"), 0x9C: ("STX", "absz"), 0x9E: ("STY", "absz"),
    0xC3: ("ADC", "absz"), 0xD3: ("SBC", "absz"), 0xC7: ("CMP", "absz"), 0xD7: ("CPX", "absz"),
    0xDB: ("AND", "absz"), 0xDF: ("ORA", "absz"), 0xCF: ("DEC", "absz"), 0xEF: ("INC", "absz"),
    0x04: ("ADY", "imm"), 0x0F: ("ADX", "imm"), 0x07: ("CPZ", "imm"),
    0xD2: ("MUL", "imm"), 0xF2: ("MUL", "imm"), 0xF3: ("DIV", "imm"),
}
LEN = dict(MODE_LENGTHS, zpz=2, absz=3)


def load(rom_path):
    data = Path(rom_path).read_bytes()
    return data[16:16 + 0x200000]


def reader(prg, banks):
    def read(a):
        if 0x6000 <= a < 0x8000:
            return prg[61 * 0x2000 + (a - 0x6000)]
        if a >= 0x8000:
            return prg[banks[(a - 0x8000) >> 13] * 0x2000 + (a & 0x1FFF)]
        return 0
    return read


def fmt(mode, a, b, pc):
    w = a | b << 8
    return {
        "imp": "", "acc": "A", "imm": f"#${a:02X}", "zp": f"${a:02X}", "zpx": f"${a:02X},X", "zpy": f"${a:02X},Y",
        "zpz": f"${a:02X},Z", "indx": f"(${a:02X},X)", "indy": f"(${a:02X}),Y", "abs": f"${w:04X}",
        "absx": f"${w:04X},X", "absy": f"${w:04X},Y", "absz": f"${w:04X},Z", "ind": f"(${w:04X})",
        "rel": f"${(pc + 2 + (a - 256 if a > 127 else a)) & 0xFFFF:04X}",
    }[mode]


def disassemble(read, start, count):
    pc = start
    out = []
    for _ in range(count):
        op = read(pc)
        name, mode = EXT.get(op) or OPCODES[op]
        n = LEN[mode]
        a, b = read(pc + 1), read(pc + 2)
        raw = " ".join(f"{read(pc + i):02X}" for i in range(n))
        out.append(f"{pc:04X}: {raw:<9} {name} {fmt(mode, a, b, pc)}")
        pc = (pc + n) & 0xFFFF
    return out


if __name__ == "__main__":
    prg = load(sys.argv[1])
    banks = [int(x, 16) for x in sys.argv[2].split(",")]
    print("\n".join(disassemble(reader(prg, banks), int(sys.argv[3], 16), int(sys.argv[4]) if len(sys.argv) > 4 else 40)))
