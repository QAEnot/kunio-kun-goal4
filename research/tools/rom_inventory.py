"""ROM read inventory (E8.a): merge the dynamic read log with the listing's data tables and a static check.

Inputs:
  * the dynamic logs written by RomReadCollector (KUNIO_ROM_INVENTORY=1), one per test project:
    artifacts/rom-reads.<assembly>.json (PRG/CHR offsets read, first reader per range; a game-code reader wins
    over a test reader; bytes seen only from tests are kept with reader "tests only", because the collector's cap
    on stack re-checks can hide a later game-code reader of the same byte);
  * the annotated listing (private, Kunio-kun_source/bank_0N.asm, bank_FF.asm): data rows (.byte/.word/.dbyt)
    grouped into tables, a table ending at a label line or a code row;
  * the C# sources (src/): hex literals $8000-$FFFF on lines that read ROM, mapped to PRG offsets with the
    source banks the file uses ($C000+ is the fixed bank 07).

Output: data/rom-ranges.json (offsets, lengths, readers, source; never ROM bytes) and a report on stdout:
  * every listing table any dynamic read touches is kept whole (a test may not hit every index);
  * dynamic reads outside listing data (code bytes read as data) are kept as read;
  * tables referenced only statically are added with "source": "static: <Class>";
  * static literals that hit no data table and no dynamic read are listed for a human.

usage: python research/tools/rom_inventory.py data/rom-ranges.json artifacts/rom-reads.*.json
       (also writes artifacts/rom-inventory.summary.md: tables for research/notes/ROM_DATA.md)
"""
import json
import pathlib
import re
import subprocess
import sys

ROW = re.compile(r"^.{11} 0x([0-9A-F]{6}) [0-9A-F]{2}:[0-9A-F]{4}: ((?:[0-9A-F]{2} )+)\s*(\S+)")
DATA = {".byte", ".word", ".dbyt"}
LABEL = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*:")
READ = re.compile(r"ReadByte|ReadWord|\.Slice\(Classic|ReadChr")
READ_LINE = re.compile(r"\b(rom|prg|_rom)\b|ReadByte|ReadWord|Source\(|Offset\(")
LITERAL = re.compile(r"0x([89A-Fa-f][0-9A-Fa-f]{3})\b")
SOURCE_BANK = re.compile(r"Source\(\s*([0-7])\s*,")
HELPER_BANK = re.compile(r"\bBank0([0-7])\b|\bB([0-7])\(")
COMMENT = re.compile(r"//.*$")
PRG_SIZE = 0x20000


def main_checkout() -> pathlib.Path:
    here = pathlib.Path(__file__).resolve().parents[2]
    try:
        out = subprocess.check_output(["git", "-C", str(here), "worktree", "list", "--porcelain"], text=True)
        return pathlib.Path(out.splitlines()[0].split(" ", 1)[1])
    except (OSError, subprocess.CalledProcessError):
        return here


def load_tables(source: pathlib.Path) -> list:
    """Per PRG offset: table id (>= 0) for listing data, -1 otherwise."""
    table = [-1] * PRG_SIZE
    next_id = 0
    for name in [f"bank_0{b}.asm" for b in range(7)] + ["bank_FF.asm"]:
        current = -1
        for line in (source / name).read_text(encoding="utf-8", errors="replace").splitlines():
            if LABEL.match(line):
                current = -1
                continue
            m = ROW.match(line)
            if not m:
                continue
            if m.group(3) not in DATA:
                current = -1
                continue
            if current < 0:
                current = next_id
                next_id += 1
            offset = int(m.group(1), 16) - 0x10
            for i in range(len(m.group(2).split())):
                if 0 <= offset + i < PRG_SIZE:
                    table[offset + i] = current
    return table


def prg_offset(bank: int, address: int) -> int:
    if address >= 0xC000:
        return 0x1C000 + (address - 0xC000)
    return bank * 0x4000 + (address - 0x8000)


def cpu(offset: int) -> str:
    if offset >= 0x1C000:
        return f"07:{0xC000 + offset - 0x1C000:04X}"
    return f"{offset // 0x4000:02X}:{0x8000 + offset % 0x4000:04X}"


def static_hits(roots: list) -> list:
    """(class, line, address, candidate PRG offsets) for every ROM-reading literal."""
    hits = []
    for root in roots:
        for path in sorted(pathlib.Path(root).rglob("*.cs")):
            text = path.read_text(encoding="utf-8")
            if not READ.search(text) or path.name == "ClassicPrgRom.cs":
                continue
            banks = {int(b) for b in SOURCE_BANK.findall(text)} | {int(a or b) for a, b in HELPER_BANK.findall(text)}
            switchable = sorted(b for b in banks if b < 7) or list(range(7))
            for number, line in enumerate(text.splitlines(), 1):
                code = COMMENT.sub("", line)
                if not READ_LINE.search(code):
                    continue
                for m in LITERAL.finditer(code):
                    address = int(m.group(1), 16)
                    candidates = [7] if address >= 0xC000 else switchable
                    hits.append((path.stem, f"{path.as_posix()}:{number}", address,
                                 [prg_offset(b, address) for b in candidates]))
    return hits


def write_summary(path: pathlib.Path, entries: list) -> None:
    """Markdown tables for research/notes/ROM_DATA.md: bytes per source bank and per reader."""
    banks = {}
    readers = {}
    for e in entries:
        if e["kind"] == "prg":
            bank = e["cpu"][:2]
            banks[bank] = banks.get(bank, 0) + e["length"]
        for r in e["readers"]:
            item = readers.setdefault((e["kind"], r), [0, 0, set()])
            item[0] += e["length"] / len(e["readers"])
            item[1] += 1
            if e["kind"] == "prg":
                item[2].add(e["cpu"][:2])
    lines = ["| Source bank | PRG bytes kept | of 16 KiB |", "|---|---:|---:|"]
    for bank in sorted(banks):
        lines.append(f"| {bank} | {banks[bank]} | {100 * banks[bank] / 0x4000:.1f}% |")
    lines += ["", "| Reader | Kind | Bytes (shared ranges split evenly) | Ranges | Banks |", "|---|---|---:|---:|---|"]
    for (kind, r), (count, ranges, used) in sorted(readers.items(), key=lambda kv: (-kv[1][0], kv[0])):
        lines.append(f"| {r} | {kind} | {count:.0f} | {ranges} | {', '.join(sorted(used))} |")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> int:
    out_path = pathlib.Path(sys.argv[1])
    logs = [json.loads(pathlib.Path(p).read_text(encoding="utf-8")) for p in sys.argv[2:]]
    table = load_tables(main_checkout() / "Kunio-kun_source")

    reader = [None] * PRG_SIZE
    chr_reader = [None] * 0x20000
    whole = []
    for log in logs:
        whole += log.get("wholeSpanReads", [])
        for r in log["ranges"]:
            target = chr_reader if r["kind"] == "chr" else reader
            start = int(r["start"], 16)
            for o in range(start, start + r["length"]):
                if target[o] is None or target[o].startswith("test:"):
                    target[o] = r["readers"][0]
    test_only = sum(1 for x in reader if x is not None and x.startswith("test:"))
    for o in range(PRG_SIZE):
        if reader[o] is not None and reader[o].startswith("test:"):
            reader[o] = "tests only"     # kept: the cap on re-checks may hide a later game-code reader

    keep = [None] * PRG_SIZE          # per offset: set of readers
    source = [None] * PRG_SIZE        # per offset: set of sources
    table_readers = {}
    for o in range(PRG_SIZE):
        if reader[o] is None:
            continue
        if table[o] >= 0:
            table_readers.setdefault(table[o], set()).add(reader[o])
        else:
            keep[o] = {reader[o]}
            source[o] = {"dynamic"}
    static_tables = {}
    unresolved = []
    for cls, where, address, candidates in static_hits(["src"]):
        data = [o for o in candidates if table[o] >= 0]
        read = [o for o in candidates if reader[o] is not None]
        if len(candidates) == 1 and (data or read):
            chosen = candidates
        elif read:
            chosen = read
        elif len(data) == 1:
            chosen = data
        else:
            unresolved.append(f"{where}: ${address:04X} (banks {', '.join(cpu(o)[:2] for o in candidates)}): "
                              + ("several data tables" if data else "no listing data, never read"))
            continue
        for o in chosen:
            if table[o] >= 0:
                static_tables.setdefault(table[o], set()).add(cls)
            elif reader[o] is None:
                unresolved.append(f"{where}: {cpu(o)} is not listing data and was never read")
    for o in range(PRG_SIZE):
        t = table[o]
        if t < 0 or (t not in table_readers and t not in static_tables):
            continue
        keep[o] = table_readers.get(t, set()) | static_tables.get(t, set())
        src = set()
        if t in table_readers:
            src.add("dynamic")
        if t in static_tables:
            src.add("static: " + ", ".join(sorted(static_tables[t])))
        source[o] = src

    entries = []
    o = 0
    while o < PRG_SIZE:
        if keep[o] is None:
            o += 1
            continue
        start, key = o, (sorted(keep[o]), sorted(source[o]))
        while o < PRG_SIZE and keep[o] is not None and (sorted(keep[o]), sorted(source[o])) == key:
            o += 1
        entries.append({"kind": "prg", "start": f"0x{start:05X}", "cpu": cpu(start), "length": o - start,
                        "readers": key[0], "source": " + ".join(key[1])})
    o = 0
    while o < len(chr_reader):
        if chr_reader[o] is None:
            o += 1
            continue
        start, name = o, chr_reader[o]
        while o < len(chr_reader) and chr_reader[o] == name:
            o += 1
        entries.append({"kind": "chr", "start": f"0x{start:05X}", "length": o - start, "readers": [name],
                        "source": "dynamic"})

    static_only = sorted({t for t in static_tables if t not in table_readers})
    prg_total = sum(e["length"] for e in entries if e["kind"] == "prg")
    chr_total = sum(e["length"] for e in entries if e["kind"] == "chr")
    dynamic_bytes = sum(1 for x in reader if x is not None)
    document = {
        "note": "E8.a ROM read inventory: PRG/CHR offsets (PRG offset = iNES file offset - 0x10) and lengths only; "
                "no ROM bytes. Built by research/tools/rom_inventory.py from the dynamic log and the listing tables.",
        "totals": {"prgBytes": prg_total, "chrBytes": chr_total, "prgDynamicBytes": dynamic_bytes,
                   "staticOnlyTables": len(static_only)},
        "wholeSpanReads": sorted(set(whole)),
        "ranges": entries,
    }
    with out_path.open("w", encoding="utf-8", newline="\n") as f:
        f.write("{\n")
        for key in ("note", "totals", "wholeSpanReads"):
            f.write(f"  {json.dumps(key)}: {json.dumps(document[key])},\n")
        f.write('  "ranges": [\n')
        f.write(",\n".join("    " + json.dumps(e, separators=(",", ":")) for e in entries))
        f.write("\n  ]\n}\n")

    summary = pathlib.Path("artifacts") / "rom-inventory.summary.md"
    write_summary(summary, entries)
    print(f"summary: {summary}")
    print(f"PRG: {prg_total} bytes kept ({dynamic_bytes} read dynamically) in {sum(e['kind'] == 'prg' for e in entries)} ranges")
    print(f"CHR: {chr_total} bytes read through ClassicPrgRom")
    print(f"PRG bytes seen only from tests (kept, reader 'tests only'): {test_only}")
    print(f"whole-span reads: {sorted(set(whole)) or 'none'}")
    print(f"tables added from the static check only: {len(static_only)}")
    for t in static_only:
        offsets = [o for o in range(PRG_SIZE) if table[o] == t]
        print(f"  {cpu(offsets[0])} +{len(offsets)} ({', '.join(sorted(static_tables[t]))})")
    print(f"unresolved static literals: {len(unresolved)}")
    for u in unresolved:
        print("  " + u)
    return 0


if __name__ == "__main__":
    sys.exit(main())
