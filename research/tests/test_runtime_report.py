"""Meaningful synthetic regression cases for partial event traces."""

import unittest
from research.tools.runtime_report import ram_statistics, mapper_statistics, analyze, compare_states
from research.tools.nes_rom import Rom
from research.tests.test_rom_tools import fixture
from research.tests.test_trace_tools import trace_row


def row(event="exec", **changes):
    return trace_row(**(dict(event=event, instruction_id="1", pc_prg_offset="24576") | changes))


def write(address, value, **changes):
    return row("write", write_addr=str(address), write_value=str(value), **changes)


class RuntimeReportTests(unittest.TestCase):
    def setUp(self):
        self.rom = Rom(fixture())

    def test_ram_mirrors_unknown_first_value_and_same_writes(self):
        stats = ram_statistics([write(2,7), write(0x802,7), write(2,8,frame="1"), write(0x2000,1)])
        self.assertEqual(stats["writes"],3)
        s = stats["addresses"][0]
        self.assertEqual((s["address"],s["changes"],s["same_value_writes"]),(2,1,1))
        self.assertEqual(s["frames"],[0,1])
        self.assertIn("not recorded", stats["reads"])

    def test_write_frame_takes_precedence_over_instruction_frame(self):
        s = ram_statistics([write(3,1,frame="2",write_frame="3")])["addresses"][0]
        self.assertEqual(s["frames"],[3])

    def test_aliases_partial_mapping_and_redundant_writes(self):
        rows = [write(0x9ffe,6), write(0x9fff,0), write(0x8001,0), write(0x8001,1)]
        s = mapper_statistics(rows,self.rom)
        self.assertEqual(s["writes"][1]["mapping_after"],[0,None,2,3])
        self.assertEqual(s["switch_events"],1)
        self.assertEqual(s["changed_windows"],1)

    def test_mode_swap_changes_two_windows(self):
        s = mapper_statistics([write(0x8000,6),write(0x8001,0),write(0x8000,0x46)],self.rom)
        self.assertEqual((s["switch_events"],s["changed_windows"]),(1,2))

    def test_observed_mapping_contradiction(self):
        s = mapper_statistics([row(pc="0xE001")],self.rom)
        self.assertEqual(len(s["contradictions"]),1)

    def test_limit_and_gap_are_not_complete(self):
        result = analyze([row(),row(instruction_id="3")],self.rom,2)
        self.assertFalse(result["quality"]["complete"])
        self.assertEqual(result["quality"]["coverage"],"instruction_limit_reached")
        self.assertEqual(result["quality"]["issues"][0]["issue"],"exec ID gap/restart")

    def test_snapshot_and_frame_errors(self):
        result = analyze([row(frame="2"),write(2,1,frame="1",a="9")],self.rom)
        self.assertEqual({s["issue"] for s in result["quality"]["issues"]},
                         {"frame regression","write snapshot mismatch"})

    def test_profile_comparison_and_adjacency_groups(self):
        a = analyze([row(),write(2,1),write(3,1)],self.rom)
        b = analyze([row(),write(2,1),row(frame="1",instruction_id="2"),write(2,2,frame="1",instruction_id="2")],self.rom)
        self.assertEqual(a["ram"]["groups"],[dict(start=2,end=3,band="no_observed_change")])
        result = compare_states(a,b)
        self.assertEqual(result[0]["right_writes_per_sampled_frame"],1)
        self.assertEqual(result[1]["right_writes"],0)


if __name__ == "__main__":
    unittest.main()
