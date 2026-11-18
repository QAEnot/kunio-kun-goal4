"""Read-only helpers for agents: compact routine listings and ROM table bytes.

Usage (from the repository root):
  python research/tools/asm.py list 06 84A8            # routine until the first RTS (max 80 lines)
  python research/tools/asm.py list 07 C326 --max 200  # longer routine, labels kept
  python research/tools/asm.py list 06 8ABC --data     # keep .byte/.word rows (tables)
  python research/tools/asm.py bytes 06 8ABC 16        # 16 bytes of source bank 06 at $8ABC
  python research/tools/asm.py word 06 803F            # little-endian word
  python research/tools/asm.py reach 05 97F5           # all code reachable in the bank (follows
                                                       # JSR/branches/JMP and jump tables after JSR C053/EC8F)

Banks are the source-listing banks: 00..06 map to Kunio-kun_source/bank_0N.asm at $8000-$BFFF,
07 is the fixed bank (bank_FF.asm, $C000-$FFFF). Both inputs are private and git-ignored
(Kunio-kun_source/, research/roms/); nothing is written. When the listings are missing, `list`
falls back to a linear disassembly of the ROM bytes (no labels; .byte rows are not detected).
"""
import argparse
import re
import sys
from pathlib import Path

def _main_checkout() -> Path:
    """The private inputs live only in the main checkout; worktrees find them there."""
    here = Path(__file__).resolve().parents[2]
    try:
        import subprocess
        listing = subprocess.check_output(["git", "-C", str(here), "worktree", "list", "--porcelain"], text=True)
        return Path(listing.splitlines()[0].split(" ", 1)[1])
    except Exception:
        return here


ROOT = _main_checkout()
SOURCE = ROOT / "Kunio-kun_source"
ROM = ROOT / "research" / "roms" / "Kunio-kun no Nekketsu Soccer League (Japan).nes"
ROW = re.compile(r"^[A-Z0-9\- ]*0x[0-9A-F]{6} (?:[0-9A-F]{2}:)?([0-9A-F]{4}): ((?:[0-9A-F]{2} )+)\s*(.*)$")


def listing_file(bank: int) -> Path:
    return SOURCE / ("bank_FF.asm" if bank == 7 else f"bank_{bank:02d}.asm")


FORMATS = {"imp": "", "acc": " A", "imm": " #${:02X}", "zp": " ${:02X}", "zpx": " ${:02X},X",
           "zpy": " ${:02X},Y", "indx": " (${:02X},X)", "indy": " (${:02X}),Y", "abs": " ${:04X}",
           "absx": " ${:04X},X", "absy": " ${:04X},Y", "ind": " (${:04X})"}


def rom_list(bank: int, address: int, maximum: int) -> None:
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    from disassemble_6502 import OPCODES, MODE_LENGTHS
    rom = ROM.read_bytes()
    for _ in range(maximum):
        op = rom_byte(rom, bank, address)
        name, mode = OPCODES[op]
        size = MODE_LENGTHS[mode]
        raw = [rom_byte(rom, bank, address + i) for i in range(size)]
        if mode == "rel":
            operand = f" ${(address + 2 + (raw[1] - 256 if raw[1] > 127 else raw[1])) & 0xFFFF:04X}"
        elif size == 3:
            operand = FORMATS[mode].format(raw[1] | raw[2] << 8)
        elif size == 2:
            operand = FORMATS[mode].format(raw[1])
        else:
            operand = FORMATS[mode]
        print(f"{address:04X} {name}{operand}")
        if name in ("RTS", "RTI"):
            break
        address += size


def cmd_list(bank: int, address: int, maximum: int, data: bool) -> None:
    if not listing_file(bank).exists():
        rom_list(bank, address, maximum)
        return
    lines = listing_file(bank).read_text(encoding="utf-8", errors="replace").splitlines()
    key = f"{bank:02X}:{address:04X}: " if bank != 7 else f"07:{address:04X}: "
    start = next((i for i, line in enumerate(lines) if key in line), None)
    if start is None:
        sys.exit(f"{key.strip()} not found in {listing_file(bank).name}")
    printed = 0
    for line in lines[start:]:
        if re.match(r"^(bra|loc|sub|tbl|ofs|off)_", line):
            print(line.rstrip())
            continue
        m = ROW.match(line)
        if not m:
            continue
        text = re.sub(r"\s+;.*$", "", m.group(3)).replace("ram_", "")
        if not data and (text.startswith(".byte") or text.startswith(".word")):
            continue
        print(f"{m.group(1)} {text}")
        printed += 1
        if text.startswith("RTS") or text.startswith("RTI") or printed >= maximum:
            break


def rom_byte(rom: bytes, bank: int, address: int) -> int:
    if bank == 7:
        if not 0xC000 <= address <= 0xFFFF:
            sys.exit("bank 07 is mapped at $C000-$FFFF")
        return rom[16 + 0x1C000 + address - 0xC000]
    if not 0x8000 <= address <= 0xBFFF:
        sys.exit("banks 00..06 are mapped at $8000-$BFFF")
    return rom[16 + bank * 0x4000 + address - 0x8000]


def disassemble(rom: bytes, bank: int, address: int):
    """(text, size, mnemonic, mode, operand) of one instruction from the ROM."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    from disassemble_6502 import OPCODES, MODE_LENGTHS
    name, mode = OPCODES[rom_byte(rom, bank if address < 0xC000 else 7, address)]
    size = MODE_LENGTHS[mode]
    raw = [rom_byte(rom, bank if address + i < 0xC000 else 7, address + i) for i in range(size)]
    if mode == "rel":
        value = (address + 2 + (raw[1] - 256 if raw[1] > 127 else raw[1])) & 0xFFFF
        operand = f" ${value:04X}"
    elif size == 3:
        value = raw[1] | raw[2] << 8
        operand = FORMATS[mode].format(value)
    elif size == 2:
        value = raw[1]
        operand = FORMATS[mode].format(value)
    else:
        value, operand = None, FORMATS[mode]
    return f"{name}{operand}", size, name, mode, value


def cmd_reach(bank: int, entry: int) -> None:
    """Every instruction of the bank reachable from entry; calls into $C000+ are listed, not followed."""
    rom = ROM.read_bytes()
    seen, rows, fixed, todo = set(), {}, set(), [entry]
    while todo:
        a = todo.pop()
        while a not in seen and 0x8000 <= a < 0xC000:
            seen.add(a)
            text, size, name, mode, value = disassemble(rom, bank, a)
            rows[a] = text
            if name == "JSR" and value in (0xC053, 0xEC8F):
                k, entries = a + 3, []
                while len(entries) < 16:
                    w = rom_byte(rom, bank, k) | rom_byte(rom, bank, k + 1) << 8
                    if not 0x8000 <= w < 0xC000 or k in seen:
                        break
                    entries.append(w)
                    k += 2
                rows[a] += "   ; jump table: " + " ".join(f"{i}:{w:04X}" for i, w in enumerate(entries))
                todo += entries
                break
            if name == "JSR":
                if value >= 0xC000:
                    fixed.add(value)
                else:
                    todo.append(value)
            if name in ("RTS", "RTI", "KIL"):
                break
            if name == "JMP":
                if mode == "abs":
                    a = value
                    continue
                break
            if mode == "rel":
                todo.append(value)
            a += size
    previous = None
    for a in sorted(rows):
        if previous is not None and a != previous:
            print("     ...")
        print(f"{a:04X} {rows[a]}")
        previous = a + disassemble(rom, bank, a)[1]
    print(f"; {len(rows)} instructions; fixed-bank calls: {' '.join(f'{c:04X}' for c in sorted(fixed))}")


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    p = sub.add_parser("list")
    p.add_argument("bank", type=lambda s: int(s, 16))
    p.add_argument("address", type=lambda s: int(s, 16))
    p.add_argument("--max", type=int, default=80)
    p.add_argument("--data", action="store_true")
    r = sub.add_parser("reach")
    r.add_argument("bank", type=lambda s: int(s, 16))
    r.add_argument("address", type=lambda s: int(s, 16))
    for name in ("bytes", "word"):
        q = sub.add_parser(name)
        q.add_argument("bank", type=lambda s: int(s, 16))
        q.add_argument("address", type=lambda s: int(s, 16))
        if name == "bytes":
            q.add_argument("count", type=int, nargs="?", default=16)
    args = parser.parse_args()
    if args.command == "list":
        cmd_list(args.bank, args.address, args.max, args.data)
        return
    if args.command == "reach":
        cmd_reach(args.bank, args.address)
        return
    rom = ROM.read_bytes()
    if args.command == "word":
        lo, hi = rom_byte(rom, args.bank, args.address), rom_byte(rom, args.bank, args.address + 1)
        print(f"{hi << 8 | lo:04X}")
    else:
        print(" ".join(f"{rom_byte(rom, args.bank, args.address + i):02X}" for i in range(args.count)))


if __name__ == "__main__":
    main()
