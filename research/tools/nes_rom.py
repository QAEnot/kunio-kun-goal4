"""Read-only iNES / NES 2.0 layout and checksum inspection."""

import argparse
import hashlib
import json
from pathlib import Path


def rom_size(low, high, unit):
    """NES 2.0 linear or exponent/multiplier encoding."""
    return (1 << (low >> 2)) * (2 * (low & 3) + 1) if high == 15 else ((high << 8) | low) * unit


class Rom:
    def __init__(self, data):
        if len(data) < 16 or data[:4] != b"NES\x1a":
            raise ValueError("Missing or truncated NES header")
        self.data = data
        h = self.header = data[:16]
        tag = h[7] & 12
        if tag not in (0, 8):
            raise ValueError("Unsupported header format marker")
        self.nes2 = tag == 8
        self.mapper = (h[6] >> 4) | (h[7] & 240) | ((h[8] & 15) << 8 if self.nes2 else 0)
        self.submapper = h[8] >> 4 if self.nes2 else None
        self.prg_size = rom_size(h[4], h[9] & 15, 16384) if self.nes2 else h[4] * 16384
        self.chr_size = rom_size(h[5], h[9] >> 4, 8192) if self.nes2 else h[5] * 8192
        self.trainer_size = 512 if h[6] & 4 else 0
        self.prg_offset = 16 + self.trainer_size
        self.chr_offset = self.prg_offset + self.prg_size
        self.end = self.chr_offset + self.chr_size
        if not self.prg_size:
            raise ValueError("PRG ROM is empty")
        if len(data) < self.end:
            raise ValueError("Truncated trainer, PRG or CHR data")

    @classmethod
    def read(cls, path):
        return cls(Path(path).read_bytes())

    def summary(self):
        warnings = []
        if not self.nes2 and any(self.header[12:16]):
            warnings.append("Nonzero iNES reserved bytes: mapper metadata may be contaminated")
        if len(self.data) > self.end:
            warnings.append("Trailing data present; not interpreted")
        return dict(format="NES 2.0" if self.nes2 else "iNES", header_hex=self.header.hex(" "),
                    mapper=self.mapper, submapper=self.submapper, file_size=len(self.data),
                    sha256=hashlib.sha256(self.data).hexdigest(), trainer_size=self.trainer_size,
                    prg_offset=self.prg_offset, prg_size=self.prg_size,
                    chr_offset=self.chr_offset, chr_size=self.chr_size,
                    trailing_size=len(self.data) - self.end,
                    battery=bool(self.header[6] & 2),
                    mirroring="four-screen" if self.header[6] & 8 else "vertical" if self.header[6] & 1 else "horizontal",
                    warnings=warnings)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("rom", type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(Rom.read(args.rom).summary(), indent=2))
    except (ValueError, OSError) as error:
        parser.exit(2, f"error: {error}\n")


if __name__ == "__main__":
    main()
