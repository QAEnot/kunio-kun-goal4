"""Tests for normalized CPU trace validation and comparison."""

import csv
from pathlib import Path
import tempfile
import unittest

from research.tools.nes_rom import Rom
from research.tools.trace_tools import compare_traces, read_trace, summarize_trace
from research.tests.test_rom_tools import fixture


ROM_PATH = Path(__file__).resolve().parents[1] / "roms" / "Kunio-kun no Nekketsu Soccer League (Japan).nes"
FIELDS = ("frame", "pc", "a", "x", "y", "sp", "p", "write_addr", "write_value", "prg_mode", "r6", "r7")


def write_trace(path, rows):
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=FIELDS)
        writer.writeheader()
        writer.writerows(rows)


def trace_row(**changes):
    row = dict(frame="0", pc="0xE000", a="0x08", x="0x00", y="0x00", sp="0xFF", p="0x24",
               write_addr="", write_value="", prg_mode="", r6="", r7="")
    row.update(changes)
    return row


class TraceTests(unittest.TestCase):
    def test_summary_maps_fixed_pc_and_names_mmc3_register(self):
        rows = [trace_row(write_addr="0x8000", write_value="0x46", prg_mode="1", r6="2", r7="3")]
        result = summarize_trace(rows, Rom(fixture()))
        self.assertEqual(result["pc_file_offsets_resolved"], 1)
        self.assertEqual(result["mmc3_register_writes"][0]["register"], "bank_select")
        self.assertEqual(result["mmc3_register_writes"][0]["pc_file_offset"], "0x6010")

    def test_observed_prg_offset_and_alias(self):
        rows = [trace_row(pc="0x8000", pc_prg_offset="8192", event="write",
                          write_addr="0x9FFF", write_value="7")]
        result = summarize_trace(rows, Rom(fixture()))
        self.assertEqual(result["mmc3_register_writes"][0]["pc_file_offset"], "0x2010")
        self.assertEqual(result["mmc3_register_writes"][0]["register"], "bank_data")

    def test_write_events_are_compared(self):
        result = compare_traces([trace_row(event="exec")], [trace_row(event="write")])
        self.assertIn("event", result["differences"][0]["changes"])

    def test_csv_validation_and_row_comparison(self):
        with tempfile.TemporaryDirectory() as directory:
            left = Path(directory) / "left.csv"
            right = Path(directory) / "right.csv"
            write_trace(left, [trace_row()])
            write_trace(right, [trace_row(a="0x09"), trace_row(frame="1")])
            left_rows, right_rows = read_trace(left), read_trace(right)
            result = compare_traces(left_rows, right_rows)
            self.assertEqual(result["length_delta"], 1)
            self.assertEqual(result["differences"][0]["changes"]["a"], {"left": "0x08", "right": "0x09"})

    def test_decimal_frame_with_leading_zero(self):
        result = summarize_trace([trace_row(frame="01")])
        self.assertEqual((result["frame_min"], result["frame_max"]), (1, 1))

    def test_invalid_write_pair_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "bad.csv"
            write_trace(path, [trace_row(write_addr="0x8000")])
            with self.assertRaisesRegex(ValueError, "write_addr and write_value"):
                read_trace(path)

    def test_partial_mapper_state_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "partial.csv"
            write_trace(path, [trace_row(prg_mode="1")])
            with self.assertRaisesRegex(ValueError, "must be all set or all empty"):
                read_trace(path)

    def test_malformed_csv_width_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "short.csv"
            path.write_text(",".join(FIELDS) + "\n0,1\n", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "row width"):
                read_trace(path)

    def test_duplicate_columns_and_invalid_instruction_id(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "bad.csv"
            path.write_text(",".join(FIELDS + ("pc",)) + "\n",encoding="utf-8")
            with self.assertRaisesRegex(ValueError,"Duplicate CSV"):
                read_trace(path)
            with path.open("w",newline="",encoding="utf-8") as stream:
                writer=csv.DictWriter(stream,fieldnames=FIELDS + ("instruction_id",))
                writer.writeheader()
                writer.writerow(trace_row(instruction_id="0"))
            with self.assertRaisesRegex(ValueError,"instruction_id is out of range"):
                read_trace(path)


if __name__ == "__main__":
    unittest.main()
