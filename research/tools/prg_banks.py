"""Inspect physical 8 KiB MMC3 PRG banks and explicit CPU mappings."""

import argparse
import json

try:
    from .nes_rom import Rom
except ImportError:
    from nes_rom import Rom


class Mmc3:
    def __init__(self, rom):
        if rom.mapper != 4 or rom.submapper not in (None, 0):
            raise ValueError("Only standard mapper 4 / submapper 0 is supported")
        self.rom = rom
        self.count = rom.prg_size // 8192
        if rom.prg_size % 8192 or self.count < 4 or self.count > 64 or self.count & (self.count - 1):
            raise ValueError("Expected power-of-two MMC3 PRG size, 4..64 banks")

    def offset(self, bank, within=0):
        if not 0 <= bank < self.count or not 0 <= within < 8192:
            raise ValueError("Physical bank or offset out of range")
        return self.rom.prg_offset + bank * 8192 + within

    def mapping(self, mode, r6, r7):
        if mode not in (0, 1) or not 0 <= r6 <= 255 or not 0 <= r7 <= 255:
            raise ValueError("Mode must be 0/1; registers must be bytes")
        a, b = (r6 & 63) & (self.count - 1), (r7 & 63) & (self.count - 1)
        return [a, b, self.count - 2, self.count - 1] if mode == 0 else [self.count - 2, b, a, self.count - 1]

    def resolve(self, address, mode, r6, r7):
        if not 0x8000 <= address <= 0xffff:
            raise ValueError("CPU address must be $8000..$FFFF")
        bank = self.mapping(mode, r6, r7)[(address - 0x8000) // 8192]
        return self.offset(bank, address & 8191)

    def vectors(self):
        result = {}
        for name, address in (("NMI", 0xfffa), ("RESET", 0xfffc), ("IRQ", 0xfffe)):
            offset = self.offset(self.count - 1, address & 8191)
            target = int.from_bytes(self.rom.data[offset:offset + 2], "little")
            result[name] = dict(cpu_address=address, file_offset=offset, target=target,
                                target_file_offset=self.offset(self.count - 1, target & 8191) if target >= 0xe000 else None)
        return result


def number(value):
    return int(value, 0)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("rom")
    parser.add_argument("--bank", type=number, help="Physical 8 KiB bank index")
    parser.add_argument("--offset", type=number, default=0)
    parser.add_argument("--length", type=number, default=64)
    parser.add_argument("--mode", type=int, choices=(0, 1))
    parser.add_argument("--r6", type=number)
    parser.add_argument("--r7", type=number)
    parser.add_argument("--cpu", type=number)
    args = parser.parse_args()
    try:
        mmc = Mmc3(Rom.read(args.rom))
        print(json.dumps(dict(bank_size=8192, bank_count=mmc.count, vectors=mmc.vectors()), indent=2))
        state = (args.mode, args.r6, args.r7)
        if any(v is not None for v in state) or args.cpu is not None:
            if any(v is None for v in state):
                raise ValueError("Explicit --mode, --r6 and --r7 are required together")
            print(json.dumps(dict(zip(("8000", "A000", "C000", "E000"), mmc.mapping(*state)))))
            if args.cpu is not None:
                print(f"CPU ${args.cpu:04X} -> file 0x{mmc.resolve(args.cpu, *state):X}")
        if args.bank is not None:
            start = mmc.offset(args.bank, args.offset)
            if args.length < 1 or args.offset + args.length > 8192:
                raise ValueError("Dump must remain inside one bank")
            for pos in range(start, start + args.length, 16):
                print(f"{pos:08X}: {mmc.rom.data[pos:min(pos + 16, start + args.length)].hex(' ')}")
    except (ValueError, OSError) as error:
        parser.exit(2, f"error: {error}\n")


if __name__ == "__main__":
    main()
