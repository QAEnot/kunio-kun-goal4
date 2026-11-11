"""Tests for static 6502 decoding and control-flow analysis."""

from pathlib import Path
import unittest

from research.tools.disassemble_6502 import Instruction, cpu_to_file_offset, decode_instruction, unresolved_mmc3_writes, walk_control_flow
from research.tests.test_rom_tools import fixture
from research.tools.nes_rom import Rom
from research.tools.prg_banks import Mmc3


ROM_PATH = Path(__file__).resolve().parents[1] / "roms" / "Kunio-kun no Nekketsu Soccer League (Japan).nes"


class DecoderTests(unittest.TestCase):
    def test_addressing_modes_and_relative_wrap(self):
        data = bytearray(16 + 4 * 8192)
        data[:4] = bytes.fromhex("4e 45 53 1a")
        data[4:8] = bytes((2, 0, 0x40, 0))
        bank_start = 16 + 3 * 8192
        data[bank_start:bank_start + 8] = bytes.fromhex("a9 2a 8d 00 80 d0 fb ea")
        rom = Rom(bytes(data))
        self.assertEqual(decode_instruction(rom, 0xE000).operand, "#$2A")
        store = decode_instruction(rom, 0xE002)
        self.assertEqual((store.mnemonic, store.mode, store.operand), ("STA", "abs", "$8000"))
        branch = decode_instruction(rom, 0xE005)
        self.assertEqual((branch.mnemonic, branch.target, branch.operand), ("BNE", 0xE002, "$E002"))

    def test_fixed_mapping_needs_no_register_state(self):
        if not ROM_PATH.exists():
            self.skipTest("Private ROM absent")
        rom = Rom.read(ROM_PATH)
        reset = decode_instruction(rom, 0xFD8F)
        self.assertEqual((reset.mnemonic, reset.raw), ("SEI", (0x78,)))
        self.assertEqual(decode_instruction(rom, 0xFD8E).file_offset, 0x1FD9E)

    def test_switchable_cpu_mapping_requires_explicit_state(self):
        rom = Rom(fixture())
        mmc = Mmc3(rom)
        with self.assertRaisesRegex(ValueError, "Explicit MMC3"):
            cpu_to_file_offset(mmc, 0xC123)
        self.assertEqual(cpu_to_file_offset(mmc, 0xC123, 1, 3, 5), 0x6133)

    def test_actual_reset_sequence(self):
        if not ROM_PATH.exists():
            self.skipTest("Private ROM absent")
        rom = Rom.read(ROM_PATH)
        addresses = (0xFD8F, 0xFD90, 0xFD91, 0xFD93, 0xFD96)
        decoded = [decode_instruction(rom, address) for address in addresses]
        self.assertEqual([(item.mnemonic, item.operand) for item in decoded],
                         [("SEI", ""), ("CLD", ""), ("LDA", "#$08"), ("STA", "$2000"), ("STA", "$4C")])

    def test_data_dependent_mapper_writes_remain_unresolved(self):
        indirect = Instruction(0xE010, 0x1E020, 0x91, "STA", "indy", (0x91, 0x20), "($20),Y", None)
        indexed = Instruction(0xE020, 0x1E030, 0x9D, "STA", "absx", (0x9D, 0xFF, 0x7F), "$7FFF,X", None)
        results = unresolved_mmc3_writes((indirect, indexed))
        self.assertEqual(len(results), 2)
        self.assertIn("data-dependent", results[0]["reason"])
        self.assertIn("may reach mapper space", results[1]["reason"])

    def test_unofficial_nop_and_bank_boundary(self):
        data = bytearray(fixture())
        # Instruction at end of bank 0 continues into bank 1 in CPU space.
        data[16 + 8190:16 + 8192] = bytes.fromhex("0c 34")
        data[16 + 8192] = 0x12
        item = decode_instruction(Rom(bytes(data)), 0x9ffe, 0, 0, 1)
        self.assertEqual((item.mnemonic, item.operand, item.length), ("NOP", "$1234", 3))

    def test_branch_call_and_indirect_termination(self):
        data = bytearray(fixture())
        base = 16 + 3 * 8192
        data[base:base + 12] = bytes.fromhex("d0 04 20 09 e0 60 6c 00 02 ea 60 ea")
        instructions, external = walk_control_flow(Rom(bytes(data)), [0xe000])
        self.assertEqual([i.address for i in instructions], [0xe000, 0xe002, 0xe005, 0xe006, 0xe009, 0xe00a])
        self.assertEqual(external, [])

    def test_all_addressing_modes(self):
        examples = [("ea", "imp", ""), ("0a", "acc", "A"), ("a9 12", "imm", "#$12"),
                    ("a5 12", "zp", "$12"), ("b5 12", "zpx", "$12,X"),
                    ("b6 12", "zpy", "$12,Y"), ("a1 12", "indx", "($12,X)"),
                    ("b1 12", "indy", "($12),Y"), ("ad 34 12", "abs", "$1234"),
                    ("bd 34 12", "absx", "$1234,X"), ("b9 34 12", "absy", "$1234,Y"),
                    ("6c 34 12", "ind", "($1234)"), ("d0 fe", "rel", "$E000")]
        for raw, mode, operand in examples:
            data = bytearray(fixture())
            start = 16 + 3 * 8192
            payload = bytes.fromhex(raw)
            data[start:start + len(payload)] = payload
            item = decode_instruction(Rom(bytes(data)), 0xe000)
            with self.subTest(mode=mode):
                self.assertEqual((item.mode, item.operand, item.length), (mode, operand, len(payload)))


if __name__ == "__main__":
    unittest.main()
