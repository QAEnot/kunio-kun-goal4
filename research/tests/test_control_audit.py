import unittest

from research.tools.control_audit import inventory_listing


class ControlAuditTests(unittest.TestCase):
    def test_decoded_operand_not_symbol_spelling_controls_inventory(self):
        source = "\n".join([
            "C - - - - - 0x018C57 06:8C47: BD 50 06  LDA renamed_field,X",
            "C - - - - - 0x018C5A 06:8C4A: 10 25     BPL target",
            "C - - - - - 0x018C5C 06:8C4C: 8D 68 05  STA arbitrary_name",
        ])
        refs, indirect = inventory_listing(source)
        self.assertEqual(2, len(refs))
        self.assertEqual("sign_branch", refs[0]["hint"])
        self.assertEqual(12, refs[0]["physical_bank"])
        self.assertEqual("control_assignment", refs[1]["field"])
        self.assertEqual("write", refs[1]["access"])
        self.assertEqual(0, indirect)

    def test_data_indirect_and_unrelated_bases_are_not_direct_references(self):
        source = "\n".join([
            "- D 0 - - - 0x000010 00:8000: BD 50 06  .byte $BD, $50, $06",
            "C - - - - - 0x000013 00:8003: B1 0C     LDA (pointer),Y",
            "C - - - - - 0x000015 00:8005: BD 4F 06  LDA previous_array,X",
        ])
        refs, indirect = inventory_listing(source)
        self.assertEqual([], refs)
        self.assertEqual(1, indirect)

    def test_masks_mirrors_and_rmw_are_mechanical_evidence(self):
        source = "\n".join([
            "C - - - - - 0x000010 00:8000: AD 50 0E  LDA mirrored",
            "C - - - - - 0x000013 00:8003: 29 30     AND #$30",
            "C - - - - - 0x000015 00:8005: CE 69 05  DEC assignment",
        ])
        refs, _ = inventory_listing(source)
        self.assertEqual(0xE50, refs[0]["bus_base"])
        self.assertEqual(0x650, refs[0]["normalized_base"])
        self.assertEqual("mask_30", refs[0]["hint"])
        self.assertEqual("read_write", refs[1]["access"])


if __name__ == "__main__":
    unittest.main()
