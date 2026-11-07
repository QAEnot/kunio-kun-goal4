"""Synthetic fixtures only; the proprietary ROM is optional."""

import hashlib
from pathlib import Path
import unittest

from research.tools.nes_rom import Rom, rom_size
from research.tools.prg_banks import Mmc3


def fixture(nes2=False, trainer=False, chr_units=0):
    h = bytearray(16)
    h[:4] = b"NES\x1a"
    h[4:8] = bytes((2, chr_units, 0x44 if trainer else 0x40, 8 if nes2 else 0))
    return bytes(h) + bytes(512 if trainer else 0) + b"".join(bytes([i]) * 8192 for i in range(4)) + bytes(chr_units * 8192)


class HeaderTests(unittest.TestCase):
    def test_ines_layout_trainer_chr_and_hash(self):
        data = fixture(trainer=True, chr_units=1)
        r = Rom(data)
        self.assertEqual((r.mapper, r.submapper, r.prg_offset, r.chr_offset), (4, None, 528, 33296))
        self.assertEqual(r.summary()["sha256"], hashlib.sha256(data).hexdigest())
        self.assertEqual(r.summary()["format"], "iNES")

    def test_nes2_extended_mapper_and_sizes(self):
        data = bytearray(fixture(True))
        data[8] = 0xA3
        r = Rom(bytes(data))
        self.assertEqual((r.mapper, r.submapper), (0x304, 10))
        self.assertEqual(rom_size(1, 1, 16384), 257 * 16384)
        self.assertEqual(rom_size((14 << 2) | 2, 15, 16384), 81920)
        data[4] = 15 << 2
        data[9] = 15
        self.assertEqual(Rom(bytes(data)).prg_size, 32768)

    def test_invalid_and_truncated(self):
        for data in (b"", b"NES\x1a", bytes(16), fixture()[:-1]):
            with self.subTest(size=len(data)), self.assertRaises(ValueError):
                Rom(data)
        for index, value in ((7, 4), (4, 0), (6, 0x44), (5, 1)):
            data = bytearray(fixture())
            data[index] = value
            with self.subTest(index=index), self.assertRaises(ValueError):
                Rom(data)

    def test_trailing_and_reserved_warnings(self):
        data = bytearray(fixture())
        data[12] = 1
        r = Rom(bytes(data) + b"extra")
        self.assertEqual(r.summary()["trailing_size"], 5)
        self.assertEqual(len(r.summary()["warnings"]), 2)


class MapperTests(unittest.TestCase):
    def test_modes_and_register_masks(self):
        m = Mmc3(Rom(fixture()))
        self.assertEqual(m.mapping(0, 0xFD, 0xFE), [1, 2, 2, 3])
        self.assertEqual(m.mapping(1, 0, 1), [2, 1, 0, 3])
        for mode, expected in ((0, [0, 1, 2, 3]), (1, [2, 1, 0, 3])):
            for slot, bank in enumerate(expected):
                for within in (0, 8191):
                    off = m.resolve(0x8000 + slot * 8192 + within, mode, 0, 1)
                    self.assertEqual(m.rom.data[off], bank)

    def test_vectors_use_prg_not_end_of_file(self):
        data = bytearray(fixture(True, True, 1))
        start = 528 + 32768 - 6
        data[start:start + 6] = bytes.fromhex("23 e1 56 f4 89 c7")
        v = Mmc3(Rom(bytes(data))).vectors()
        self.assertEqual([v[k]["target"] for k in ("NMI", "RESET", "IRQ")], [0xe123, 0xf456, 0xc789])
        self.assertEqual(v["NMI"]["file_offset"], start)
        self.assertIsNone(v["IRQ"]["target_file_offset"])

    def test_rejections(self):
        m = Mmc3(Rom(fixture()))
        for operation in (lambda: m.mapping(2, 0, 0), lambda: m.mapping(0, -1, 0),
                          lambda: m.resolve(0x7fff, 0, 0, 0), lambda: m.offset(4),
                          lambda: m.offset(0, 8192)):
            with self.assertRaises(ValueError):
                operation()
        data = bytearray(fixture())
        data[6] = 0
        with self.assertRaises(ValueError):
            Mmc3(Rom(bytes(data)))


class LocalRomTests(unittest.TestCase):
    def test_known_local_rom(self):
        path = Path(__file__).resolve().parents[1] / "roms" / "Kunio-kun no Nekketsu Soccer League (Japan).nes"
        if not path.exists():
            self.skipTest("Private reference ROM not installed")
        r = Rom.read(path)
        self.assertEqual(r.summary()["sha256"], "39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661")
        self.assertEqual((r.nes2, r.mapper, r.submapper, r.prg_size, r.chr_size), (True, 4, 0, 131072, 131072))
        self.assertEqual(r.end, len(r.data))
        v = Mmc3(r).vectors()
        self.assertEqual([v[k]["target"] for k in ("NMI", "RESET", "IRQ")], [0xfff1, 0xfff4, 0xfff7])
        for name, destination in (("NMI", 0xfbbb), ("RESET", 0xfd8f), ("IRQ", 0xfcd9)):
            offset = v[name]["target_file_offset"]
            self.assertEqual(r.data[offset], 0x4c)
            self.assertEqual(int.from_bytes(r.data[offset + 1:offset + 3], "little"), destination)


if __name__ == "__main__":
    unittest.main()
