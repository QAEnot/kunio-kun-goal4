"""Join runtime writes to Classic control fields with the static listing inventory.

For every write event in Mesen traces (research/notes/TRACE_FORMAT.md) whose
internal-RAM address falls in a control field, the writer instruction is found
by instruction_id, decoded from the local ROM at its observed PRG offset and
classified by addressing mode. Writer sites are then matched against the
direct-operand inventory from the annotated listing.

Output contains addresses, mnemonics, modes, operands, values and counts.
It never contains source text or ROM bytes. Traces are deduplicated by SHA-256.
Absence of a site in traces means "not observed", not "never executed".
"""

import argparse
from collections import defaultdict
import hashlib
import json
from pathlib import Path

from .control_audit import READ_MODIFY_WRITE, inventory_listing, listing_instructions
from .disassemble_6502 import MODE_LENGTHS, OPCODES, WRITE_MNEMONICS
from .nes_rom import Rom
from .source_audit import audit_directory
from .trace_tools import parse_int, read_trace

FIELDS = {
    "control_assignment": (0x568, 0x56B),
    "position_control": (0x650, 0x65B),
    "keeper_control_backup": (0x68C, 0x68D),
}


def field_of(address):
    """Field name for a CPU bus address, or None. Internal RAM mirrors are normalized."""
    if address is None or not 0 <= address < 0x2000:
        return None
    normalized = address & 0x7FF
    return next((name for name, (start, end) in FIELDS.items() if start <= normalized <= end), None)


def decode_at(data, file_offset):
    """Mnemonic, mode and operand of the instruction at a whole-file offset."""
    opcode = data[file_offset]
    mnemonic, mode = OPCODES[opcode]
    length = MODE_LENGTHS[mode]
    operand_bytes = data[file_offset + 1:file_offset + length]
    operand = int.from_bytes(operand_bytes, "little") if operand_bytes else None
    return mnemonic, mode, operand


def classify(mode, operand):
    if mode in {"abs", "absx", "absy"}:
        if field_of(operand) is not None:
            return "direct"
        return "indexed_other_base" if mode != "abs" else "absolute_other"
    if mode in {"indx", "indy"}:
        return "indirect"
    if mode in {"zp", "zpx", "zpy"}:
        return "zero_page"
    return "other"


def collect_writes(path):
    """Yield one record per control-field write event in a trace file."""
    rows = read_trace(path)
    execs = {}
    for line, row in enumerate(rows, start=2):
        event = row.get("event") or "exec"
        instruction_id = parse_int(row.get("instruction_id"))
        if event == "exec":
            execs[instruction_id] = (line, row)
        address = parse_int(row.get("write_addr"))
        field = field_of(address)
        if field is None:
            continue
        if event == "write":
            exec_line, writer = execs.get(instruction_id, (None, None))
        else:  # legacy one-row-per-instruction format
            exec_line, writer = line, row
        if writer is None:
            yield dict(line=line, field=field, address=address & 0x7FF,
                       value=parse_int(row["write_value"]), writer=None)
            continue
        yield dict(line=line, exec_line=exec_line, field=field, address=address & 0x7FF,
                   value=parse_int(row["write_value"]), frame=parse_int(writer["frame"]),
                   pc=parse_int(writer["pc"]), pc_prg_offset=parse_int(writer.get("pc_prg_offset")),
                   writer=True)


def unique_traces(paths):
    seen = {}
    for path in sorted(paths, key=lambda p: p.name):
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        seen.setdefault(digest, path)
    return [(path, digest) for digest, path in seen.items()]


def join_writes(trace_paths, rom_data, prg_offset, static_refs):
    """Aggregate observed writer sites and compare them with static write references."""
    static_writes = {r["file_offset"]: r for r in static_refs if r["access"] != "read"}
    sites = {}
    unattributed = []
    traces = []
    for path, digest in unique_traces(trace_paths):
        count = 0
        for record in collect_writes(path):
            count += 1
            if not record["writer"] or record["pc_prg_offset"] is None:
                unattributed.append(dict(trace=path.name, line=record["line"], address=record["address"]))
                continue
            file_offset = prg_offset + record["pc_prg_offset"]
            site = sites.get(file_offset)
            if site is None:
                mnemonic, mode, operand = decode_at(rom_data, file_offset)
                site = sites[file_offset] = dict(
                    file_offset=file_offset, physical_bank=record["pc_prg_offset"] // 0x2000,
                    pc=record["pc"], mnemonic=mnemonic, mode=mode, operand=operand,
                    classification=classify(mode, operand),
                    in_static_inventory=file_offset in static_writes,
                    fields=set(), addresses=set(), values=set(), write_events=0,
                    traces=set(), example=dict(trace=path.name, line=record["line"],
                                               exec_line=record["exec_line"], frame=record["frame"]))
            site["fields"].add(record["field"])
            site["addresses"].add(record["address"])
            site["values"].add(record["value"])
            site["write_events"] += 1
            site["traces"].add(path.name)
        traces.append(dict(file=path.name, sha256=digest, control_write_events=count))

    observed = sorted(sites.values(), key=lambda s: s["file_offset"])
    for site in observed:
        for key in ("fields", "addresses", "values", "traces"):
            site[key] = sorted(site[key])
    unobserved = sorted(
        (dict(file_offset=r["file_offset"], source_bank=r["source_bank"], pc=r["pc"],
              mnemonic=r["mnemonic"], field=r["field"])
         for offset, r in static_writes.items() if offset not in sites),
        key=lambda r: r["file_offset"])
    by_class = defaultdict(int)
    for site in observed:
        by_class[site["classification"]] += 1
    return dict(
        traces=traces,
        observed_sites=observed,
        unobserved_static_write_sites=unobserved,
        unattributed_writes=unattributed,
        counts=dict(observed_sites=len(observed), static_write_sites=len(static_writes),
                    observed_static_sites=sum(s["in_static_inventory"] for s in observed),
                    observed_sites_by_class=dict(sorted(by_class.items())),
                    unattributed_writes=len(unattributed)),
        scope="Writes observed in the supplied traces only. Unobserved sites may still run in other states.",
    )


OBJECT_INDEX_MAX = 0x12  # objects 0..18; larger indices need loop-range evidence


def static_candidates(instructions):
    """Write sites that are not direct field operands but could still store into a field.

    Indirect stores are listed for manual pointer review. Indexed stores from a
    lower base are candidates when base + index can reach a field; the minimum
    index required is reported. Neither list proves that a write happens.
    """
    indirect = []
    indexed = []
    for ins in instructions:
        writes = ins["mnemonic"] in WRITE_MNEMONICS or ins["mnemonic"] in READ_MODIFY_WRITE
        if not writes:
            continue
        location = dict(source=ins["source"], source_bank=ins["source_bank"], pc=ins["pc"],
                        file_offset=ins["file_offset"], physical_bank=ins["physical_bank"],
                        mnemonic=ins["mnemonic"], mode=ins["mode"])
        raw = ins["raw"]
        if ins["mode"] in {"indx", "indy"}:
            indirect.append(location | dict(pointer=raw[1]))
            continue
        if ins["mode"] not in {"absx", "absy"} or len(raw) != 3:
            continue
        base = raw[1] | raw[2] << 8
        if base >= 0x2000 or field_of(base) is not None:
            continue
        normalized = base & 0x7FF
        reach = [(start - normalized, name) for name, (start, end) in FIELDS.items()
                 if normalized < start and normalized + 0xFF >= start]
        if reach:
            min_index, field = min(reach)
            indexed.append(location | dict(base=normalized, nearest_field=field, min_index=min_index))
    return dict(
        indirect_write_sites=indirect,
        indexed_other_base_candidates=sorted(indexed, key=lambda r: (r["min_index"], r["file_offset"])),
        counts=dict(indirect_write_sites=len(indirect),
                    indexed_other_base_candidates=len(indexed),
                    indexed_within_object_range=sum(r["min_index"] <= OBJECT_INDEX_MAX for r in indexed)),
    )


def candidate_executions(trace_paths, prg_offset, candidates):
    """Observed index-register range for each indexed candidate site in the traces.

    Uses the exec snapshot before the instruction, so the index value is exact.
    A site with max_index < min_index never reached a field in these traces.
    """
    by_offset = {c["file_offset"]: c for c in candidates}
    stats = {}
    for path, _ in unique_traces(trace_paths):
        for row in read_trace(path):
            if (row.get("event") or "exec") != "exec":
                continue
            offset = parse_int(row.get("pc_prg_offset"))
            if offset is None or offset + prg_offset not in by_offset:
                continue
            candidate = by_offset[offset + prg_offset]
            index = parse_int(row["x"] if candidate["mode"] == "absx" else row["y"])
            entry = stats.setdefault(candidate["file_offset"], dict(executions=0, max_index=0, traces=set()))
            entry["executions"] += 1
            entry["max_index"] = max(entry["max_index"], index)
            entry["traces"].add(path.name)
    for candidate in candidates:
        entry = stats.get(candidate["file_offset"])
        candidate["observed"] = None if entry is None else dict(
            executions=entry["executions"], max_index=entry["max_index"], traces=sorted(entry["traces"]),
            reached_field=entry["max_index"] >= candidate["min_index"])
    executed = [c for c in candidates if c["observed"]]
    return dict(executed_sites=len(executed),
                executed_within_object_range=sum(c["min_index"] <= OBJECT_INDEX_MAX for c in executed),
                reached_field=sum(c["observed"]["reached_field"] for c in executed))


def audit_control_writes(source_dir, rom_path, trace_paths):
    rom = Rom.read(rom_path)
    identity = audit_directory(source_dir, rom)
    if identity["mismatch_rows"]:
        raise ValueError("Source listing does not match ROM")
    refs = []
    instructions = []
    for path in sorted(Path(source_dir).glob("bank_*.asm")):
        text = path.read_text(encoding="utf-8-sig")
        found, _ = inventory_listing(text, path.name, FIELDS)
        refs.extend(found)
        instructions.extend(listing_instructions(text, path.name))
    result = join_writes(trace_paths, rom.data, rom.prg_offset, refs)
    result["static"] = static_candidates(instructions)
    result["static"]["counts"]["runtime"] = candidate_executions(
        trace_paths, rom.prg_offset, result["static"]["indexed_other_base_candidates"])
    result["counts"]["static"] = result["static"]["counts"]
    result["rom_sha256"] = identity["rom_sha256"]
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source_dir", type=Path)
    parser.add_argument("rom", type=Path)
    parser.add_argument("--traces", type=Path, default=Path("research/traces"))
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    paths = [p for p in args.traces.glob("*.csv")
             if not p.name.startswith("synthetic") and not p.name.endswith((".input.csv", ".ports.csv"))]
    result = audit_control_writes(args.source_dir, args.rom, paths)
    args.output.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(result["counts"], indent=2))


if __name__ == "__main__":
    main()
