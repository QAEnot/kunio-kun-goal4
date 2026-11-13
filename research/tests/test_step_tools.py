"""Synthetic tests for step_schedule.py and nmi_writes.py (no private inputs)."""
import csv
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import nmi_writes  # noqa: E402
import step_schedule  # noqa: E402

HEADER = ["frame", "pc", "a", "x", "y", "sp", "p", "write_addr", "write_value", "prg_mode", "r6", "r7",
          "event", "instruction_id", "pc_prg_offset", "write_frame"]


def exec_row(frame, pc, offset, sp=0xF0, a=0, x=0):
    return [frame, pc, a, x, 0, sp, 0, "", "", "", "", "", "exec", 0, offset, ""]


def write_row(frame, pc, address, value):
    return [frame, pc, 0, 0, 0, 0, 0, address, value, "", "", "", "write", 0, "", frame]


class StepToolTests(unittest.TestCase):
    def setUp(self):
        self.prg = bytearray(0x20000)
        self.prg[0x1FCD8] = 0x40  # RTI at 07:FCD8
        rows = [
            exec_row(1, 0xC478, 0x1C478),
            exec_row(1, 0xEE35, 0x1EE35),
            exec_row(1, 0xFFF1, 0x1FFF1, sp=0xED),     # NMI
            write_row(1, 0xFCC1, 0x51, 1),
            exec_row(1, 0xFCD8, 0x1FCD8, sp=0xED),     # RTI
            write_row(1, 0xFCD8, 0x52, 9),             # still inside the handler row
            exec_row(2, 0xEDCD, 0x1EDCD),
            write_row(2, 0xEDCD, 0x08, 0x10),          # main loop, not interrupt
            exec_row(2, 0xAAC8, 0x1AAC8, x=3),
            exec_row(3, 0xC478, 0x1C478),
            exec_row(4, 0xC478, 0x1C478),
        ]
        self.dir = tempfile.TemporaryDirectory()
        self.trace = Path(self.dir.name) / "t.csv"
        with self.trace.open("w", newline="") as f:
            w = csv.writer(f)
            w.writerow(HEADER)
            w.writerows(rows)

    def tearDown(self):
        self.dir.cleanup()

    def test_interrupt_writes_end_after_rti_row(self):
        result = nmi_writes.scan(self.trace, bytes(self.prg))
        self.assertEqual(result["entries"], {"nmi": 1})
        self.assertEqual(set(result["writes"]), {"0051", "0052"})

    def test_steps_split_at_main_loop_and_list_calls(self):
        steps = step_schedule.scan(self.trace, bytes(self.prg))
        self.assertEqual(len(steps), 3)
        self.assertEqual(steps[0]["interrupts"], {"nmi": 1})
        self.assertEqual([c.split("@")[0] for c in steps[0]["calls"]], ["rng", "pads", "AAC8:3"])
        self.assertEqual(steps[1]["calls"], [])


if __name__ == "__main__":
    unittest.main()
