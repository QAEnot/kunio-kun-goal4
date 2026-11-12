import tempfile
import unittest
from pathlib import Path

from research.tools.a5_report import MESEN_VERSION, ROM_SHA256, build_report, inspect_capture


class A5ReportTests(unittest.TestCase):
    def fixture(self, folder):
        path = Path(folder) / "a5-synthetic.csv"
        ram = bytearray(2048)
        ram[0x57] = 0x81
        ram[0x5D] = 2
        ram[0x568:0x56C] = bytes((0, 10, 255, 255))
        prefix = "frame,pc,a,x,y,sp,p,write_addr,write_value,prg_mode,r6,r7,event,instruction_id,pc_prg_offset,write_frame\n"
        rows = []
        def row(pc, event, instruction, address="", value="", offset=""):
            rows.append(f"7,{pc},0,0,0,253,36,{address},{value},,,," +
                        f"{event},{instruction},{offset},\n")
        row(0xEE06, "exec", 1)
        row(0xEE06, "write", 1, 4, 128)
        row(0xEE06, "write", 1, 8, 128)
        row(0xEE05, "exec", 2)
        row(0xEE06, "exec", 3)
        row(0xEE06, "write", 3, 4, 0)
        row(0xEE06, "write", 3, 8, 0)
        row(0xEE05, "exec", 4)
        row(0xB4C9, "exec", 5, offset=0x134C9)
        path.write_text(prefix + "".join(rows), encoding="utf-8")
        Path(str(path) + ".start.txt").write_text(
            "format=kunio-capture-start/1\nframe=7\npc=60934\na=0\nx=0\ny=0\nsp=253\np=36\nram=" + ram.hex() + "\n",
            encoding="utf-8")
        Path(str(path) + ".meta.txt").write_text(
            f"scenario=field-a\nstop_reason=frame_window_limit\nverified_rom_sha256={ROM_SHA256}\n" +
            f"mesen_product_version={MESEN_VERSION}\nactual_region=Ntsc\nsavestate_sha256=synthetic\nexec_count=5\nfirst_frame=7\nlast_frame=7\n",
            encoding="utf-8")
        Path(str(path) + ".input.csv").write_text(
            "frame,instruction_id,port,buttons,raw,source\n7,1,0,128,a,before_EE06\n7,3,0,0,,before_EE06\n",
            encoding="utf-8")
        return path

    def test_observed_press_and_release_with_router_call(self):
        with tempfile.TemporaryDirectory() as folder:
            capture = inspect_capture(self.fixture(folder))
            self.assertEqual(capture["scenario"], "field-a")
            self.assertEqual([s["hold"] for s in capture["samples"]], [128, 0])

    def test_rejects_input_log_that_disagrees_with_game_sample(self):
        with tempfile.TemporaryDirectory() as folder:
            path = self.fixture(folder)
            sidecar = Path(str(path) + ".input.csv")
            sidecar.write_text(sidecar.read_text().replace(",128,a,", ",64,b,"), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "ROM sampled"):
                inspect_capture(path)

    def test_rejects_incomplete_suite_and_duplicate_scenarios(self):
        with tempfile.TemporaryDirectory() as folder:
            path = self.fixture(folder)
            with self.assertRaisesRegex(ValueError, "Missing scenarios"):
                build_report([path], require_suite=True)
            with self.assertRaisesRegex(ValueError, "Duplicate scenarios"):
                build_report([path, path])

    def test_rejects_unfinished_capture(self):
        with tempfile.TemporaryDirectory() as folder:
            path = self.fixture(folder)
            sidecar = Path(str(path) + ".meta.txt")
            sidecar.write_text(sidecar.read_text().replace("frame_window_limit", "instruction_limit"), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "did not finish"):
                inspect_capture(path)


if __name__ == "__main__":
    unittest.main()
