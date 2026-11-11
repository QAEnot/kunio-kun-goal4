"""Synthetic listing fixtures; no copyrighted ROM bytes."""

import unittest

from research.tools.nes_rom import Rom
from research.tools.source_audit import audit_listing


class SourceAuditTests(unittest.TestCase):
    def setUp(self):
        self.rom = Rom(b"NES\x1a" + bytes([1, 0]) + bytes(10) + bytes(16384))

    def test_match_and_unique_coverage(self):
        row = "C - - - - - 0x000010 00:8000: 00 00     TEST"
        result, covered = audit_listing(row + "\n" + row, self.rom)
        self.assertEqual(result, dict(rows=2, covered_bytes=2, mismatches=[]))
        self.assertEqual(covered, {16, 17})

    def test_mismatch_reports_location_without_bytes(self):
        result, _ = audit_listing("0x000010 00:8000: FF     TEST", self.rom)
        self.assertEqual(result["mismatches"], [dict(line=1, file_offset=16)])

    def test_reject_non_prg_and_empty(self):
        for source in ["; comment", "0x000000 00:8000: 00     TEST",
                       "0x00400F 00:BFFF: 00 00     TEST"]:
            with self.subTest(source=source), self.assertRaises(ValueError):
                audit_listing(source, self.rom)
