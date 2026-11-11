"""Validate, summarize, and compare Mesen CPU trace CSV files."""

import argparse
import csv
import json
from collections import Counter
from pathlib import Path

try:
    from .disassemble_6502 import cpu_to_file_offset
    from .nes_rom import Rom
    from .prg_banks import Mmc3, number
except ImportError:
    from disassemble_6502 import cpu_to_file_offset
    from nes_rom import Rom
    from prg_banks import Mmc3, number


REQUIRED_FIELDS = {"frame", "pc", "a", "x", "y", "sp", "p", "write_addr", "write_value",
                   "prg_mode", "r6", "r7"}
REGISTER_NAMES = {0x8000: "bank_select", 0x8001: "bank_data", 0xA000: "mirroring",
                  0xA001: "ram_protect", 0xC000: "irq_latch", 0xC001: "irq_reload",
                  0xE000: "irq_disable_ack", 0xE001: "irq_enable"}


def parse_int(value):
    if value is None or value.strip() == "":
        return None
    value = value.strip()
    return int(value, 16) if value.lower().startswith("0x") else int(value, 10)


def read_trace(path):
    with Path(path).open("r", encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if len(reader.fieldnames or ()) != len(set(reader.fieldnames or ())):
            raise ValueError("Duplicate CSV columns")
        fields = set(reader.fieldnames or ())
        missing = REQUIRED_FIELDS - fields
        if missing:
            raise ValueError(f"Missing trace columns: {', '.join(sorted(missing))}")
        rows = list(reader)
    for index, row in enumerate(rows, start=2):
        try:
            if None in row or any(value is None for value in row.values()):
                raise ValueError("CSV row width does not match header")
            values = {name: parse_int(row[name]) for name in ("frame", "pc", "a", "x", "y", "sp", "p")}
            if any(value is None for value in values.values()):
                empty = next(name for name, value in values.items() if value is None)
                raise ValueError(f"{empty} is empty")
            if values["frame"] < 0 or values["pc"] > 0xFFFF or values["pc"] < 0:
                raise ValueError("frame or pc is out of range")
            if any(not 0 <= values[name] <= 0xFF for name in ("a", "x", "y", "sp", "p")):
                raise ValueError("CPU register value is outside 0..255")
            if bool(row["write_addr"].strip()) != bool(row["write_value"].strip()):
                raise ValueError("write_addr and write_value must both be set or both be empty")
            write_address = parse_int(row["write_addr"])
            write_value = parse_int(row["write_value"])
            if write_address is not None and not 0 <= write_address <= 0xFFFF:
                raise ValueError("write_addr is outside 0..65535")
            if write_value is not None and not 0 <= write_value <= 0xFF:
                raise ValueError("write_value is outside 0..255")
            mapping = {name: parse_int(row[name]) for name in ("prg_mode", "r6", "r7")}
            if any(value is not None for value in mapping.values()) and any(value is None for value in mapping.values()):
                raise ValueError("prg_mode, r6 and r7 must be all set or all empty")
            if mapping["prg_mode"] is not None and mapping["prg_mode"] not in (0, 1):
                raise ValueError("prg_mode must be 0 or 1")
            if any(value is not None and not 0 <= value <= 0xFF for value in (mapping["r6"], mapping["r7"])):
                raise ValueError("r6 and r7 must be bytes")
            if row.get("event", "exec") not in {"exec", "write"}:
                raise ValueError("event must be exec or write")
            if row.get("event") == "write" and write_address is None:
                raise ValueError("write event requires an address/value pair")
            if row.get("event") == "exec" and write_address is not None:
                raise ValueError("exec event must not contain a write")
            offset = parse_int(row.get("pc_prg_offset"))
            if offset is not None and offset < 0:
                raise ValueError("pc_prg_offset must be nonnegative")
            for field in ("instruction_id", "write_frame"):
                value = parse_int(row.get(field))
                if value is not None and value < (1 if field == "instruction_id" else 0):
                    raise ValueError(f"{field} is out of range")
        except (ValueError, TypeError) as error:
            raise ValueError(f"Invalid trace row {index}: {error}") from error
    return rows


def _register(address):
    return REGISTER_NAMES.get(address & 0xE001)


def summarize_trace(rows, rom=None):
    mmc = Mmc3(rom) if rom else None
    writes = []
    mapped_pc_count = 0
    unmapped_pc_count = 0
    for index, row in enumerate(rows):
        pc = parse_int(row["pc"])
        mode, r6, r7 = (parse_int(row[name]) for name in ("prg_mode", "r6", "r7"))
        if mmc and 0x8000 <= pc <= 0xFFFF:
            try:
                observed = parse_int(row.get("pc_prg_offset"))
                if observed is not None:
                    if not 0 <= observed < rom.prg_size:
                        raise ValueError("Captured PRG offset outside ROM")
                    file_offset = rom.prg_offset + observed
                    if pc >= 0xE000 and file_offset != cpu_to_file_offset(mmc, pc):
                        raise ValueError("Captured offset contradicts fixed MMC3 bank")
                else:
                    file_offset = cpu_to_file_offset(mmc, pc, mode, r6, r7)
                row["pc_file_offset"] = f"0x{file_offset:X}"
                mapped_pc_count += 1
            except ValueError:
                row["pc_file_offset"] = ""
                unmapped_pc_count += 1
        write_address = parse_int(row["write_addr"])
        if write_address is not None and 0x8000 <= write_address <= 0xFFFF:
            writes.append({"row": index, "frame": parse_int(row["frame"]), "pc": row["pc"],
                           "write_addr": f"${write_address:04X}",
                           "write_value": f"${parse_int(row['write_value']):02X}",
                           "register": _register(write_address),
                           "pc_file_offset": row.get("pc_file_offset") or None,
                           "prg_mode": mode, "r6": r6, "r7": r7})
    return {"row_count": len(rows),
            "frame_min": min((parse_int(row["frame"]) for row in rows), default=None),
            "frame_max": max((parse_int(row["frame"]) for row in rows), default=None),
            "pc_file_offsets_resolved": mapped_pc_count,
            "pc_file_offsets_unresolved": unmapped_pc_count,
            "event_counts": dict(Counter(row.get("event", "instruction") for row in rows)),
            "write_counts_all_memory": dict(Counter(row["write_addr"] for row in rows if row["write_addr"])),
            "write_counts_by_address": dict(sorted(Counter(write["write_addr"] for write in writes).items())),
            "mmc3_register_writes": writes}


def compare_traces(left_rows, right_rows, max_differences=50):
    differences = []
    fields = sorted(REQUIRED_FIELDS | {"event", "instruction_id", "pc_prg_offset", "write_frame"})
    common_length = min(len(left_rows), len(right_rows))
    for index in range(common_length):
        changed = {field: {"left": left_rows[index].get(field), "right": right_rows[index].get(field)}
                   for field in fields if left_rows[index].get(field) != right_rows[index].get(field)}
        if changed:
            differences.append({"row": index + 1, "changes": changed})
            if len(differences) >= max_differences:
                break
    return {"left_rows": len(left_rows), "right_rows": len(right_rows),
            "length_delta": len(right_rows) - len(left_rows),
            "different_rows_reported": len(differences),
            "differences": differences}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    subparsers = parser.add_subparsers(dest="command", required=True)
    summary = subparsers.add_parser("summary", help="Summarize one trace")
    summary.add_argument("trace", type=Path)
    summary.add_argument("--rom", type=Path, help="ROM used to resolve PC to physical PRG offset")
    difference = subparsers.add_parser("diff", help="Compare two traces row by row")
    difference.add_argument("left", type=Path)
    difference.add_argument("right", type=Path)
    difference.add_argument("--max-differences", type=int, default=50)
    args = parser.parse_args()
    try:
        if args.command == "summary":
            rows = read_trace(args.trace)
            rom = Rom.read(args.rom) if args.rom else None
            result = summarize_trace(rows, rom)
        else:
            if args.max_differences < 1:
                raise ValueError("--max-differences must be positive")
            result = compare_traces(read_trace(args.left), read_trace(args.right), args.max_differences)
        print(json.dumps(result, indent=2))
    except (OSError, ValueError) as error:
        parser.exit(2, f"error: {error}\n")


if __name__ == "__main__":
    main()
