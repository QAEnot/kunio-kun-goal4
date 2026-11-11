import tempfile
import unittest
from pathlib import Path

from research.tools.control_audit import listing_instructions
from research.tools.control_writes import candidate_executions, classify, field_of, join_writes, static_candidates

HEADER = "frame,pc,a,x,y,sp,p,write_addr,write_value,prg_mode,r6,r7,event,instruction_id,pc_prg_offset,write_frame\n"


def write_trace(directory, name, rows):
    path = Path(directory) / name
    path.write_text(HEADER + "".join(row + "\n" for row in rows), encoding="utf-8")
    return path


class FieldAndClassificationTests(unittest.TestCase):
    def test_fields_normalize_internal_ram_mirrors_only(self):
        self.assertEqual("position_control", field_of(0x0E50))
        self.assertEqual("control_assignment", field_of(0x056B))
        self.assertEqual("keeper_control_backup", field_of(0x068D))
        self.assertIsNone(field_of(0x068E))
        self.assertIsNone(field_of(0x2650))  # PPU register space, not RAM

    def test_classification_uses_addressing_mode_and_operand(self):
        self.assertEqual("direct", classify("absx", 0x0650))
        self.assertEqual("indexed_other_base", classify("absx", 0x0644))
        self.assertEqual("absolute_other", classify("abs", 0x0700))
        self.assertEqual("indirect", classify("indy", 0x0C))
        self.assertEqual("zero_page", classify("zpx", 0x10))


class StaticCandidateTests(unittest.TestCase):
    def test_lists_indirect_and_reachable_indexed_writes_only(self):
        source = "\n".join([
            "C - - - - - 0x00C3F8 03:83E8: 9D 44 06  STA arr_0644,X",   # reaches $0650 with X >= $0C
            "C - - - - - 0x00C3FB 03:83EB: 91 2C     STA (ptr),Y",       # indirect
            "C - - - - - 0x00C3FD 03:83ED: 9D 50 06  STA field,X",       # direct: not a candidate
            "C - - - - - 0x00C400 03:83F0: BD 44 06  LDA arr_0644,X",    # read: not a candidate
            "C - - - - - 0x00C403 03:83F3: 9D 00 07  STA arr_0700,X",    # above every field
            "- D 0 - - - 0x00C406 03:83F6: 9D 44 06  .byte $9D, $44, $06",  # data row
        ])
        result = static_candidates(listing_instructions(source, "bank_03.asm"))
        self.assertEqual(1, result["counts"]["indirect_write_sites"])
        self.assertEqual(0x2C, result["indirect_write_sites"][0]["pointer"])
        self.assertEqual(1, result["counts"]["indexed_other_base_candidates"])
        candidate = result["indexed_other_base_candidates"][0]
        self.assertEqual(("position_control", 0x0C), (candidate["nearest_field"], candidate["min_index"]))
        self.assertEqual(1, result["counts"]["indexed_within_object_range"])


class JoinWritesTests(unittest.TestCase):
    def setUp(self):
        # Synthetic image: 16-byte header, then STA $0650,X at PRG offset 0 and STA ($0C),Y at 3.
        self.rom = bytes(16) + bytes([0x9D, 0x50, 0x06, 0x91, 0x0C]) + bytes(32)
        self.static_refs = [dict(file_offset=0x10, source_bank=7, pc=0xC000, mnemonic="STA",
                                 field="position_control", access="write"),
                            dict(file_offset=0x40, source_bank=7, pc=0xC030, mnemonic="STA",
                                 field="control_assignment", access="write"),
                            dict(file_offset=0x50, source_bank=7, pc=0xC040, mnemonic="LDA",
                                 field="control_assignment", access="read")]

    def test_writer_sites_are_attributed_and_matched_to_static_inventory(self):
        with tempfile.TemporaryDirectory() as directory:
            rows = [
                "1,49152,5,3,0,253,36,,,,,,exec,1,0,",
                "1,49152,5,3,0,253,36,1619,5,,,,write,1,0,1",    # $0653
                "1,49155,0,3,2,253,36,,,,,,exec,2,3,",
                "1,49155,0,3,2,253,36,1384,0,,,,write,2,3,1",    # $0568 via pointer
                "1,49155,0,3,2,253,36,768,0,,,,write,2,3,1",     # $0300: not a field
            ]
            first = write_trace(directory, "a.csv", rows)
            duplicate = write_trace(directory, "b.csv", rows)
            result = join_writes([first, duplicate], self.rom, 16, self.static_refs)

        self.assertEqual(1, len(result["traces"]), "identical traces are counted once")
        sites = {s["file_offset"]: s for s in result["observed_sites"]}
        self.assertEqual({0x10, 0x13}, set(sites))
        self.assertEqual("direct", sites[0x10]["classification"])
        self.assertTrue(sites[0x10]["in_static_inventory"])
        self.assertEqual([0x653], sites[0x10]["addresses"])
        self.assertEqual("indirect", sites[0x13]["classification"])
        self.assertFalse(sites[0x13]["in_static_inventory"])
        self.assertEqual(["control_assignment"], sites[0x13]["fields"])
        self.assertEqual([0x40], [s["file_offset"] for s in result["unobserved_static_write_sites"]])
        self.assertEqual(2, result["counts"]["static_write_sites"])
        self.assertEqual(0, result["counts"]["unattributed_writes"])

    def test_write_without_known_writer_is_reported_not_guessed(self):
        with tempfile.TemporaryDirectory() as directory:
            path = write_trace(directory, "c.csv", ["1,49152,5,3,0,253,36,1619,5,,,,write,9,0,1"])
            result = join_writes([path], self.rom, 16, self.static_refs)
        self.assertEqual(1, result["counts"]["unattributed_writes"])
        self.assertEqual([], result["observed_sites"])



class CandidateExecutionTests(unittest.TestCase):
    def test_reports_index_range_from_exec_snapshot(self):
        candidates = [dict(file_offset=0x10, mode="absx", min_index=0x0C),
                      dict(file_offset=0x20, mode="absy", min_index=0x02)]
        with tempfile.TemporaryDirectory() as directory:
            path = write_trace(directory, "d.csv", [
                "1,32768,0,11,0,253,36,,,,,,exec,1,0,",     # X = $0B at PRG 0 (file 0x10)
                "1,32768,0,4,0,253,36,,,,,,exec,2,0,",
                "1,32784,0,0,3,253,36,,,,,,exec,3,16,",     # Y = 3 at PRG 0x10 (file 0x20)
            ])
            counts = candidate_executions([path], 16, candidates)
        self.assertEqual(dict(executions=2, max_index=0x0B, traces=["d.csv"], reached_field=False),
                         candidates[0]["observed"])
        self.assertTrue(candidates[1]["observed"]["reached_field"])
        self.assertEqual(dict(executed_sites=2, executed_within_object_range=2, reached_field=1), counts)


if __name__ == "__main__":
    unittest.main()
