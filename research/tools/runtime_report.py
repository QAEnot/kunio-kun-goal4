"""Evidence-based RAM/write and MMC3 statistics; no CPU emulation or read inference."""

import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path

from .trace_tools import read_trace, parse_int as integer, _register
from .nes_rom import Rom
from .prg_banks import Mmc3


def evidence(line, row, rom=None):
    offset = integer(row.get("pc_prg_offset"))
    return dict(line=line, instruction_id=integer(row.get("instruction_id")),
                frame=integer(row["frame"]), pc=integer(row["pc"]),
                bank=offset // 8192 if offset is not None else None,
                bank_offset=offset % 8192 if offset is not None else None,
                file_offset=rom.prg_offset + offset if rom and offset is not None else None)


def ram_statistics(rows, rom=None):
    """Count observed internal RAM writes; mirrors normalized; first value is unknown."""
    stats = {}
    for line, row in enumerate(rows, 2):
        address = integer(row["write_addr"])
        if address is None or address >= 0x2000:
            continue
        address &= 0x7ff
        value = integer(row["write_value"])
        frame = integer(row.get("write_frame"))
        if frame is None:
            frame = integer(row["frame"])
        s = stats.setdefault(address, dict(address=address, writes=0, changes=0,
                            same_value_writes=0, frames=set(), change_frames=set(), values=set(), writers=Counter(),
                            first=evidence(line, row, rom), last_value=None))
        if s["writes"]:
            s["changes"] += value != s["last_value"]
            s["same_value_writes"] += value == s["last_value"]
            if value != s["last_value"]:
                s["change_frames"].add(frame)
        s["writes"] += 1
        s["last_value"] = value
        s["last"] = evidence(line, row, rom)
        s["frames"].add(frame)
        s["values"].add(value)
        s["writers"][(integer(row["pc"]), integer(row.get("pc_prg_offset")))] += 1
    for s in stats.values():
        s["frames"] = sorted(s["frames"])
        s["change_frames"] = sorted(s["change_frames"])
        s["values"] = sorted(s["values"])
        s["writers"] = [dict(pc=pc, prg_offset=offset, count=count)
                          for (pc, offset), count in s["writers"].most_common()]
    # Adjacency / frequency groups are search aids, not proven object structures.
    groups = []
    for address, s in sorted(stats.items()):
        band = "no_observed_change" if not s["changes"] else "multi_frame_change" if len(s["change_frames"]) > 1 else "single_frame_change"
        if groups and groups[-1]["end"] + 1 == address and groups[-1]["band"] == band:
            groups[-1]["end"] = address
        else:
            groups.append(dict(start=address, end=address, band=band))
    return dict(reads="not recorded; no read statistics available", addresses=list(stats.values()),
                writes=sum(s["writes"] for s in stats.values()), groups=groups)


def mapper_statistics(rows, rom):
    mmc = Mmc3(rom)
    select = mode = r6 = r7 = None
    writes, switches = [], []
    previous = [None, None, None, mmc.count - 1]
    contradictions, compared = [], 0
    for line, row in enumerate(rows, 2):
        pc = integer(row["pc"])
        if row.get("event") == "exec" and pc == 0xfff4:
            # A reset entry is a conservative boundary, not a hardware-default claim.
            select = mode = r6 = r7 = None
            previous = [None, None, None, mmc.count - 1]
        address = integer(row["write_addr"])
        if address is not None and address >= 0x8000:
            value = integer(row["write_value"])
            reg = address & 0xe001
            if reg == 0x8000:
                select, mode = value & 7, (value >> 6) & 1
            elif reg == 0x8001:
                if select == 6:
                    r6 = value
                elif select == 7:
                    r7 = value
                elif select is None:
                    r6 = r7 = None
            a = (r6 & (mmc.count - 1)) if r6 is not None else None
            b = (r7 & (mmc.count - 1)) if r7 is not None else None
            mapping = ([a, b, mmc.count - 2, mmc.count - 1] if mode == 0 else
                       [mmc.count - 2, b, a, mmc.count - 1] if mode == 1 else
                       [None, b, None, mmc.count - 1])
            changed = [dict(window=0x8000 + slot * 8192, before=before, after=after)
                       for slot, (before, after) in enumerate(zip(previous, mapping))
                       if before is not None and after is not None and before != after]
            event = dict(**evidence(line, row, rom), address=address, value=value,
                         register=_register(address), mapping_after=mapping, changes=changed)
            writes.append(event)
            if changed:
                switches.append(event)
            previous = mapping
        if row.get("event") == "exec" and pc >= 0x8000:
            observed = integer(row.get("pc_prg_offset"))
            tracked = previous[(pc - 0x8000) // 8192]
            if observed is not None and tracked is not None:
                compared += 1
                if observed != tracked * 8192 + (pc & 8191):
                    contradictions.append(evidence(line, row, rom))
    return dict(writes=writes, switch_events=len(switches),
                changed_windows=sum(len(e["changes"]) for e in switches),
                note="unknown-to-known mappings and redundant writes are not switches",
                mapping_checks=compared, contradictions=contradictions)


def analyze(rows, rom, instruction_limit=None):
    executions = [(i, r) for i, r in enumerate(rows, 2) if r.get("event", "exec") == "exec"]
    issues = []
    current = None
    prior_frame = None
    known_ids = all(r.get("instruction_id") for _, r in executions)
    for line, row in enumerate(rows, 2):
        frame = integer(row["frame"])
        if prior_frame is not None and frame < prior_frame:
            issues.append(dict(line=line, issue="frame regression"))
        prior_frame = frame
        if row.get("event", "exec") == "exec":
            if known_ids and integer(row["instruction_id"]) != (integer(current["instruction_id"]) + 1 if current else 1):
                issues.append(dict(line=line, issue="exec ID gap/restart"))
            current = row
        elif current and any(row.get(k) != current.get(k) for k in
                             ("instruction_id", "pc", "a", "x", "y", "sp", "p", "pc_prg_offset")):
            issues.append(dict(line=line, issue="write snapshot mismatch"))
        elif current is None:
            issues.append(dict(line=line, issue="write without exec snapshot"))
    hits = {}
    for pc in (0xfff4, 0xfd8f, 0xfff1, 0xfbbb, 0xfff7, 0xfcd9, 0xfe0d, 0xc3d4):
        hits[f"{pc:04X}"] = [evidence(i, r, rom) for i, r in executions if integer(r["pc"]) == pc]
    hot = defaultdict(lambda: dict(count=0, frames=set(), first=None))
    calls = defaultdict(lambda: dict(count=0, frames=set(), first=None))
    edges = Counter()
    for index, (line, row) in enumerate(executions):
        key = (integer(row["pc"]), integer(row.get("pc_prg_offset")))
        s = hot[key]
        s["count"] += 1
        s["frames"].add(integer(row["frame"]))
        if s["first"] is None:
            s["first"] = evidence(line, row, rom)
        if index:
            before = executions[index - 1][1]
            edges[(integer(before["pc"]), integer(before.get("pc_prg_offset")), *key)] += 1
        offset = integer(row.get("pc_prg_offset"))
        if offset is not None and 0 <= offset <= rom.prg_size - 3:
            start = rom.prg_offset + offset
            if rom.data[start] == 0x20 and index + 1 < len(executions):
                target = int.from_bytes(rom.data[start+1:start+3], "little")
                after = executions[index+1][1]
                if integer(after["pc"]) == target:
                    call_key = (target, integer(after.get("pc_prg_offset")))
                    c = calls[call_key]
                    c["count"] += 1
                    c["frames"].add(integer(row["frame"]))
                    if c["first"] is None:
                        c["first"] = evidence(line, row, rom)
    frames = {integer(r["frame"]) for _, r in executions}
    return dict(quality=dict(rows=len(rows), instructions=len(executions),
                write_events=sum(bool(r["write_addr"]) for r in rows),
                frame_min=min(frames) if frames else None, frame_max=max(frames) if frames else None,
                distinct_frames=len(frames), frame_intervals=max(frames)-min(frames) if frames else 0,
                coverage="instruction_limit_reached" if instruction_limit and len(executions) >= instruction_limit else "partial_or_unknown_end",
                complete=False, issues=issues, id_continuity_check=known_ids,
                first=evidence(*executions[0], rom) if executions else None,
                last=evidence(*executions[-1], rom) if executions else None),
                hits=hits, ram=ram_statistics(rows, rom), mapper=mapper_statistics(rows, rom),
                hot_pcs=[dict(**s["first"], executions=s["count"], frame_count=len(s["frames"]))
                         for s in sorted(hot.values(), key=lambda s: -s["count"])[:30]],
                hot_edges=[dict(from_pc=a, from_prg=ap, to_pc=b, to_prg=bp, count=n)
                           for (a, ap, b, bp), n in edges.most_common(20)],
                calls=[dict(target=key[0], target_prg_offset=key[1], count=c["count"],
                            frames=sorted(c["frames"]), first_call=c["first"])
                       for key,c in sorted(calls.items(), key=lambda item:-item[1]["count"])[:30]])


def compare_states(left, right):
    """Compare observed RAM write profiles, not full RAM states or causes."""
    a = {s["address"]: s for s in left["ram"]["addresses"]}
    b = {s["address"]: s for s in right["ram"]["addresses"]}
    fa = max(1, left["quality"]["distinct_frames"])
    fb = max(1, right["quality"]["distinct_frames"])
    return [dict(address=address, left_writes=a.get(address, {}).get("writes", 0),
                 right_writes=b.get(address, {}).get("writes", 0),
                 left_writes_per_sampled_frame=a.get(address, {}).get("writes", 0)/fa,
                 right_writes_per_sampled_frame=b.get(address, {}).get("writes", 0)/fb,
                 left_values=a.get(address, {}).get("values", []),
                 right_values=b.get(address, {}).get("values", [])) for address in sorted(a.keys() | b.keys())]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trace", type=Path)
    parser.add_argument("--rom", type=Path, required=True)
    parser.add_argument("--compare", type=Path)
    parser.add_argument("--instruction-limit", type=int)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    try:
        if args.instruction_limit is not None and args.instruction_limit <= 0:
            raise ValueError("Instruction limit must be positive")
        rom = Rom.read(args.rom)
        report = analyze(read_trace(args.trace), rom, args.instruction_limit)
        report["source"] = dict(file=args.trace.name, sha256=hashlib.sha256(args.trace.read_bytes()).hexdigest(),
                                local_rom_sha256=rom.summary()["sha256"],
                                session_rom_identity="Unknown: no capture metadata",
                                session_emulator_version="Unknown: no capture metadata")
        if args.compare:
            other = analyze(read_trace(args.compare), rom)
            report["comparison"] = dict(file=args.compare.name,
                sha256=hashlib.sha256(args.compare.read_bytes()).hexdigest(),
                note="different sampled frames and unknown inputs; not a controlled experiment",
                ram_profiles=compare_states(report, other))
        output = json.dumps(report, indent=2)
        if args.output:
            if args.output.resolve() in {args.trace.resolve(), args.rom.resolve(), args.compare.resolve() if args.compare else None}:
                raise ValueError("Output must not overwrite any input")
            args.output.write_text(output + "\n", encoding="utf-8")
        else:
            print(output)
    except (ValueError, OSError) as error:
        parser.exit(2, f"error: {error}\n")


if __name__ == "__main__":
    main()
