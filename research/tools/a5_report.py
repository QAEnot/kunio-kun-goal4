"""Validate controlled Mesen A5 captures and summarize observed match evidence.

Only private CSVs/sidecars are read. No ROM bytes or assets are exported.
CPU replay and Core parity are separate C# tests, not claims made by this tool.
"""
import argparse
import csv
import hashlib
import json
from collections import Counter
from pathlib import Path

ROM_SHA256 = "39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661"
MESEN_VERSION = "2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1"
GESTURES = {"idle": 0, "right": 1, "up-right": 9, "up": 8, "up-left": 10,
            "left": 2, "down-left": 6, "down": 4, "down-right": 5,
            "a": 128, "b": 64, "ab": 192, "right-twice": 1}
SCENARIOS = {f"{role}-{gesture}" for role in ("field", "keeper") for gesture in GESTURES}


def key_values(path):
    return dict(line.split("=", 1) for line in Path(path).read_text(encoding="utf-8-sig").splitlines() if "=" in line)


def digest(path):
    result = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            result.update(block)
    return result.hexdigest()


def check(condition, message):
    if not condition:
        raise ValueError(message)


def inspect_capture(path):
    path = Path(path)
    meta = key_values(str(path) + ".meta.txt")
    start = key_values(str(path) + ".start.txt")
    scenario = meta["scenario"]
    check(scenario in SCENARIOS, f"Unknown scenario {scenario}")
    check(meta.get("stop_reason") == "frame_window_limit", "Capture did not finish its frame window")
    check(meta.get("verified_rom_sha256") == ROM_SHA256, "Missing or unsupported verified ROM identity")
    check(meta.get("mesen_product_version") == MESEN_VERSION, "Missing or unsupported Mesen identity")
    check(meta.get("actual_region", meta.get("region")) == "Ntsc", "Expected the documented NTSC session")
    check(start.get("format") == "kunio-capture-start/1", "Unsupported start snapshot")
    ram = bytearray.fromhex(start["ram"])
    check(len(ram) == 2048, "Incomplete RAM snapshot")
    check(ram[0x58] == 0 and ram[0x5C] & 1 == 0 and ram[0x5D] == 2 and
          ram[0x568:0x56C] == bytes((0, 10, 255, 255)), "Not the required cooperative match")
    initial_ram_hash = hashlib.sha256(ram).hexdigest()
    role, gesture = scenario.split("-", 1)
    port = 0 if role == "field" else 1
    target = GESTURES[gesture]
    inputs = {}
    with Path(str(path) + ".input.csv").open(newline="", encoding="utf-8-sig") as stream:
        for row in csv.DictReader(stream):
            if row["source"] == "before_EE06" and int(row["port"]) == port:
                inputs[int(row["instruction_id"])] = int(row["buttons"])
    check(bool(inputs), "No input samples before the ROM controller read")

    instructions = writes = 0
    latest_input = None
    samples = []
    routes, motions, actions, waits = Counter(), Counter(), Counter(), Counter()
    timer_active = wind_active = 0
    rng_calls = 0
    with path.open(newline="", encoding="utf-8-sig") as stream:
        for line, row in enumerate(csv.DictReader(stream), 2):
            check(None not in row and all(v is not None for v in row.values()), f"Truncated CSV at line {line}")
            instruction = int(row["instruction_id"])
            if row["event"] == "exec":
                check(instruction == instructions + 1, f"Instruction ID gap at line {line}")
                instructions += 1
                if instructions == 1:
                    check(all(int(row[k]) == int(start[k]) for k in ("frame", "pc", "a", "x", "y", "sp", "p")),
                          "Start snapshot does not match first instruction")
                if instruction in inputs:
                    latest_input = inputs[instruction]
                pc = int(row["pc"])
                offset = int(row["pc_prg_offset"]) if row["pc_prg_offset"] else None
                if pc == 0xEE05:
                    check(latest_input is not None, "Sampled buttons without an EE06 input log")
                    hold = ram[4 + port]
                    check(hold == latest_input, f"ROM sampled {hold}, input log says {latest_input} at line {line}")
                    samples.append({"frame": int(row["frame"]), "instruction_id": instruction,
                                    "hold": hold, "press": ram[8 + port]})
                    waits[ram[0x5E6]] += 1
                if offset == 0x134C9:
                    routes[int(row["x"])] += 1
                if offset == 0x19B95:
                    slot = int(row["x"])
                    motions[slot] += 1
                    timer_active += ram[0x4BD + slot] != 0
                    wind_active += ram[0x5FC] != 0
                if pc == 0xEE35:
                    rng_calls += 1
            elif row["event"] == "write":
                check(instruction == instructions, f"Write detached from instruction at line {line}")
                writes += 1
                address, value = int(row["write_addr"]), int(row["write_value"])
                if address < 0x2000:
                    ram[address & 0x7FF] = value
                if address in (0x479, 0x483) and 0xB4C9 <= int(row["pc"]) <= 0xB726 and row["pc_prg_offset"]:
                    offset = int(row["pc_prg_offset"])
                    if 0x134C9 <= offset <= 0x13726:
                        actions[("field" if address == 0x479 else "keeper", value)] += 1
            else:
                raise ValueError(f"Unexpected event at line {line}")
    check(instructions == int(meta["exec_count"]), "Metadata instruction count differs")
    check(any(s["hold"] == target for s in samples), "Requested input was never sampled by the ROM")
    holds = [s["hold"] for s in samples]
    if gesture in ("a", "b", "ab"):
        check(any(s["press"] == target for s in samples), "Button press edge was not observed")
        check(holds[-1] == 0, "Button was not released within the captured window")
    if gesture == "right-twice":
        presses = sum(s["press"] == 1 for s in samples)
        check(presses >= 2 and holds[-1] == 0, "Two separate Right presses and final release are required")
    check(routes[port] > 0, "No input router calls for the controlled object")
    return {"file": path.name, "scenario": scenario, "sha256": digest(path),
            "savestate_sha256": meta["savestate_sha256"], "initial_ram_sha256": initial_ram_hash,
            "frames": [int(meta["first_frame"]), int(meta["last_frame"])],
            "instructions": instructions, "writes": writes, "samples": samples,
            "router_calls_by_pad": dict(routes), "integrator_calls_by_slot": dict(motions),
            "rng_calls": rng_calls, "minimum_frames_per_step_at_input": dict(waits),
            "active_timer_integrator_entries": timer_active, "active_wind_integrator_entries": wind_active,
            "action_writes": [{"role": r, "action": a, "count": n} for (r, a), n in sorted(actions.items())]}


def build_report(paths, require_suite=False):
    captures = [inspect_capture(p) for p in paths]
    scenarios = [c["scenario"] for c in captures]
    check(len(scenarios) == len(set(scenarios)), "Duplicate scenarios: select one capture per scenario")
    if require_suite:
        check(set(scenarios) == SCENARIOS, f"Missing scenarios: {sorted(SCENARIOS - set(scenarios))}")
    check(len({c["savestate_sha256"] for c in captures}) <= 1, "Different starting savestates")
    check(len({c["initial_ram_sha256"] for c in captures}) <= 1, "Different initial RAM images")
    return {"scope": "Controlled input observations; CPU and Core parity require separate C# tests",
            "captures": captures, "scenario_count": len(captures),
            "instructions": sum(c["instructions"] for c in captures)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("captures", nargs="+", type=Path)
    parser.add_argument("--require-suite", action="store_true")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    report = build_report(args.captures, args.require_suite)
    args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(f"Validated {report['scenario_count']} scenarios, {report['instructions']} instructions; report: {args.output}")


if __name__ == "__main__":
    main()
