"""Validate private power-on origin probes; emit only evidence summaries.

No snapshots or ROM data are production inputs. Callback PCs can point after
the store, so writer_prg is an observation, not an instruction attribution.
"""
import argparse
import csv
import importlib.util
import json
import os
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
SPEC = importlib.util.spec_from_file_location(
    "startup_survey", ROOT / "tasks/E3-match-start/E3.1-survey/a-init-chain/verify_start.py")
survey = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(survey)


def check_origin_anchors():
    rom = Path(os.environ.get("KUNIO_ROM", str(ROOT / "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"))).read_bytes()
    for bank, pc, opcode, mode, operand in (
        (2, 0xAE5A, "STA", "indy", 0x2C),
        (2, 0xAC4B, "STA", "abs", 0x300),
        (7, 0xC486, "INC", "abs", 0x300),
    ):
        offset = 16 + bank * 0x4000 + pc - (0xC000 if bank == 7 else 0x8000)
        assert survey.OPCODES[rom[offset]] == (opcode, mode)
        length = survey.MODE_LENGTHS[mode]
        assert int.from_bytes(rom[offset + 1:offset + length], "little") == operand
    print("PASS: title indirect-clear, attract counter-clear and main-loop INC anchors")


def advance(state):
    low, high = state & 255, state >> 8
    bit = ((low ^ high) >> 1) & 1
    return (low >> 1) | (bit << 7) | (((high >> 1) | ((low & 1) << 7)) << 8)


def verify(folder, stem, counter_stem=None):
    survey.check_probe(folder, stem)
    entries = survey.read_boundaries(folder / (stem + ".boundaries.txt"))
    target = entries[-1]["ram"]
    facts = dict(line.split("=", 1) for line in
                 (folder / (stem + ".inheritance.txt")).read_text().splitlines())
    power = bytes.fromhex(facts["reset_ram"])
    assert len(power) == 2048 and not any(power), "Requires observed AllZeros power-on RAM"
    rows = list(csv.DictReader((folder / (stem + ".origins.csv")).open()))
    assert len(rows) == 2048
    assert [int(r["address"]) for r in rows] == list(range(2048))
    for row in rows:
        address = int(row["address"])
        assert int(row["value"]) == target[address], f"origin/target mismatch at {address:04X}"
        if int(row["frame"]) == -1:
            assert target[address] == power[address]
    # FDED..FE0B ORs $25 into two old-RAM bytes; these are both zero in
    # the observed power-on profile. This is not an arbitrary user seed.
    state = 0x2525
    for _ in range(int(facts["rng_calls"])):
        state = advance(state)
    assert state == target[0x45] | target[0x46] << 8, "RNG call-count provenance failed"
    selected = [4, 8, 0x45, 0x46, 0x5A, 0x300, 0x45A, 0x45C, 0x55A, 0x603]
    report = {
        "stem": stem, "frame": int(facts["frame"]),
        "rng_calls": int(facts["rng_calls"]),
        "completed_menu_steps": int(facts["completed_menu_steps"]),
        "counter_matches_naive_step_count": int(facts["completed_menu_steps"]) & 255 == target[0x300],
        "unwritten": sum(int(r["frame"]) == -1 for r in rows),
        "selected_origins": [rows[a] for a in selected],
        "factory_ready": False,
        "unresolved": "Native boot/title/team-menu scheduling and per-mode input/seed correspondence",
    }
    if counter_stem:
        survey.check_probe(folder, counter_stem)
        counter_target = survey.read_boundaries(folder / (counter_stem + ".boundaries.txt"))[-1]["ram"]
        assert counter_target == target, "Focused counter run must have the identical full-RAM endpoint"
        value, increments, resets = 0, 0, []
        for row in csv.DictReader((folder / (counter_stem + ".counter.csv")).open()):
            next_value, pc = int(row["value"]), int(row["writer_pc"])
            if pc == 0xC489:
                if next_value != value:  # 6502 RMW writes both old and new values.
                    assert next_value == (value + 1) & 255
                    increments += 1
            else:
                assert next_value == 0
                assert pc in (0xED48, 0xAE5C, 0xAC4E), f"Unexpected counter writer {pc:04X}"
                if pc == 0xAE5C:
                    resets.append(int(row["frame"]))
            value = next_value
        assert increments == int(facts["completed_menu_steps"])
        assert value == target[0x300]
        report["counter_history"] = {"increments": increments, "title_clear_frames": resets}
    print(f"PASS: {stem}: 2048 origins agree; {facts['rng_calls']} RNG calls from reset seed; "
          f"{facts['completed_menu_steps']} menu steps observed; no factory readiness claim")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stem", required=True)
    parser.add_argument("--folder", type=Path, default=ROOT / "research/traces/start-survey")
    parser.add_argument("--report", type=Path)
    parser.add_argument("--counter-stem")
    args = parser.parse_args()
    survey.check_rom()
    check_origin_anchors()
    report = verify(args.folder, args.stem, args.counter_stem)
    if args.report:
        # Private evidence only, never stage this output.
        args.report.write_text(json.dumps(report, indent=2) + "\n")
