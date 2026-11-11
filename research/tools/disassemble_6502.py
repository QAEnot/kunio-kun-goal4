"""Static NMOS 6502 disassembly for ROM-backed CPU address ranges."""

import argparse
from collections import deque
from dataclasses import asdict, dataclass
import json
from pathlib import Path

try:
    from .nes_rom import Rom
    from .prg_banks import Mmc3, number
except ImportError:
    from nes_rom import Rom
    from prg_banks import Mmc3, number


MODE_ROWS = tuple(row.split() for row in (
    "imp indx imp indx zp zp zp zp imp imm acc imm abs abs abs abs",
    "rel indy imp indy zpx zpx zpx zpx imp absy imp absy absx absx absx absx",
    "abs indx imp indx zp zp zp zp imp imm acc imm abs abs abs abs",
    "rel indy imp indy zpx zpx zpx zpx imp absy imp absy absx absx absx absx",
    "imp indx imp indx zp zp zp zp imp imm acc imm abs abs abs abs",
    "rel indy imp indy zpx zpx zpx zpx imp absy imp absy absx absx absx absx",
    "imp indx imp indx zp zp zp zp imp imm acc imm ind abs abs abs abs",
    "rel indy imp indy zpx zpx zpx zpx imp absy imp absy absx absx absx absx",
    "imm indx imm indx zp zp zp zp imp imm imp imm abs abs abs abs",
    "rel indy imp indy zpx zpx zpy zpy imp absy imp absy absx absx absy absy",
    "imm indx imm indx zp zp zp zp imp imm imp imm abs abs abs abs",
    "rel indy imp indy zpx zpx zpy zpy imp absy imp absy absx absx absy absy",
    "imm indx imm indx zp zp zp zp imp imm imp imm abs abs abs abs",
    "rel indy imp indy zpx zpx zpx zpx imp absy imp absy absx absx absx absx",
    "imm indx imm indx zp zp zp zp imp imm imp imm abs abs abs abs",
    "rel indy imp indy zpx zpx zpx zpx imp absy imp absy absx absx absx absx",
))

MNEMONIC_ROWS = tuple(row.split() for row in (
    "BRK ORA KIL SLO NOP ORA ASL SLO PHP ORA ASL ANC NOP ORA ASL SLO",
    "BPL ORA KIL SLO NOP ORA ASL SLO CLC ORA NOP SLO NOP ORA ASL SLO",
    "JSR AND KIL RLA BIT AND ROL RLA PLP AND ROL ANC BIT AND ROL RLA",
    "BMI AND KIL RLA NOP AND ROL RLA SEC AND NOP RLA NOP AND ROL RLA",
    "RTI EOR KIL SRE NOP EOR LSR SRE PHA EOR LSR ALR JMP EOR LSR SRE",
    "BVC EOR KIL SRE NOP EOR LSR SRE CLI EOR NOP SRE NOP EOR LSR SRE",
    "RTS ADC KIL RRA NOP ADC ROR RRA PLA ADC ROR ARR JMP ADC ROR RRA",
    "BVS ADC KIL RRA NOP ADC ROR RRA SEI ADC NOP RRA NOP ADC ROR RRA",
    "NOP STA NOP SAX STY STA STX SAX DEY NOP TXA XAA STY STA STX SAX",
    "BCC STA KIL AHX STY STA STX SAX TYA STA TXS TAS SHY STA SHX AHX",
    "LDY LDA LDX LAX LDY LDA LDX LAX TAY LDA TAX LAX LDY LDA LDX LAX",
    "BCS LDA KIL LAX LDY LDA LDX LAX CLV LDA TSX LAS LDY LDA LDX LAX",
    "CPY CMP NOP DCP CPY CMP DEC DCP INY CMP DEX AXS CPY CMP DEC DCP",
    "BNE CMP KIL DCP NOP CMP DEC DCP CLD CMP NOP DCP NOP CMP DEC DCP",
    "CPX SBC NOP ISC CPX SBC INC ISC INX SBC NOP SBC CPX SBC INC ISC",
    "BEQ SBC KIL ISC NOP SBC INC ISC SED SBC NOP ISC NOP SBC INC ISC",
))

OPCODES = {
    opcode: (MNEMONIC_ROWS[opcode >> 4][opcode & 15], MODE_ROWS[opcode >> 4][opcode & 15])
    for opcode in range(256)
}
MODE_LENGTHS = {"imp": 1, "acc": 1, "imm": 2, "zp": 2, "zpx": 2, "zpy": 2,
                "indx": 2, "indy": 2, "rel": 2, "abs": 3, "absx": 3,
                "absy": 3, "ind": 3}
WRITE_MNEMONICS = {"STA", "STX", "STY", "SAX", "AHX", "TAS", "SHY", "SHX",
                   "ASL", "LSR", "ROL", "ROR", "INC", "DEC", "SLO", "RLA",
                   "SRE", "RRA", "DCP", "ISC"}
BRANCH_MNEMONICS = {"BCC", "BCS", "BEQ", "BMI", "BNE", "BPL", "BVC", "BVS"}


@dataclass(frozen=True)
class Instruction:
    address: int
    file_offset: int
    opcode: int
    mnemonic: str
    mode: str
    raw: tuple
    operand: str
    target: int | None

    @property
    def length(self):
        return MODE_LENGTHS[self.mode]

    def to_dict(self):
        result = asdict(self)
        result["raw"] = " ".join(f"{byte:02X}" for byte in self.raw)
        result["address"] = f"${self.address:04X}"
        result["file_offset"] = f"0x{self.file_offset:X}"
        result["target"] = f"${self.target:04X}" if self.target is not None else None
        return result


def cpu_to_file_offset(mmc, address, mode=None, r6=None, r7=None):
    """Resolve ROM-backed CPU addresses; fixed $E000-$FFFF needs no state."""
    if not 0x8000 <= address <= 0xFFFF:
        raise ValueError("CPU address must be in ROM space $8000..$FFFF")
    if address >= 0xE000:
        return mmc.offset(mmc.count - 1, address & 0x1FFF)
    if mode is None or r6 is None or r7 is None:
        raise ValueError("Explicit MMC3 mode, R6 and R7 are required below $E000")
    return mmc.resolve(address, mode, r6, r7)


def decode_instruction(rom, address, mode=None, r6=None, r7=None):
    mmc = Mmc3(rom)
    file_offset = cpu_to_file_offset(mmc, address, mode, r6, r7)
    opcode = rom.data[file_offset]
    mnemonic, addressing = OPCODES[opcode]
    length = MODE_LENGTHS[addressing]
    raw = tuple(rom.data[cpu_to_file_offset(mmc, (address + i) & 0xFFFF, mode, r6, r7)]
                for i in range(length))
    operand_bytes = raw[1:]
    target = None
    if addressing == "imp":
        operand = ""
    elif addressing == "acc":
        operand = "A"
    elif addressing == "imm":
        operand = f"#${operand_bytes[0]:02X}"
    elif addressing in ("zp", "zpx", "zpy"):
        suffix = {"zp": "", "zpx": ",X", "zpy": ",Y"}[addressing]
        operand = f"${operand_bytes[0]:02X}{suffix}"
    elif addressing in ("indx", "indy"):
        suffix = ",X)" if addressing == "indx" else "),Y"
        operand = f"(${operand_bytes[0]:02X}{suffix}"
    elif addressing == "rel":
        displacement = operand_bytes[0] - 256 if operand_bytes[0] & 0x80 else operand_bytes[0]
        target = (address + 2 + displacement) & 0xFFFF
        operand = f"${target:04X}"
    else:
        value = operand_bytes[0] | (operand_bytes[1] << 8)
        target = value if mnemonic in ("JMP", "JSR") and addressing == "abs" else None
        if addressing == "ind":
            operand = f"(${value:04X})"
        else:
            suffix = {"abs": "", "absx": ",X", "absy": ",Y"}[addressing]
            operand = f"${value:04X}{suffix}"
    return Instruction(address, file_offset, opcode, mnemonic, addressing, raw, operand, target)


def walk_control_flow(rom, entry_points, mode=None, r6=None, r7=None, limit=20000):
    """Explore both branch outcomes; do not infer registers, RAM or returns."""
    queue = deque(entry_points)
    visited = set()
    instructions = {}
    external_edges = set()
    while queue and len(instructions) < limit:
        address = queue.popleft()
        if address in visited or not 0xE000 <= address <= 0xFFFF:
            if not 0xE000 <= address <= 0xFFFF:
                external_edges.add(address)
            continue
        visited.add(address)
        try:
            instruction = decode_instruction(rom, address, mode, r6, r7)
        except ValueError:
            continue
        instructions[address] = instruction
        following = (address + instruction.length) & 0xFFFF
        if instruction.mnemonic in BRANCH_MNEMONICS:
            queue.extend((following, instruction.target))
        elif instruction.mnemonic == "JSR":
            queue.extend((following, instruction.target))
        elif instruction.mnemonic == "JMP":
            if instruction.mode == "abs":
                queue.append(instruction.target)
        elif instruction.mnemonic not in {"RTS", "RTI", "BRK", "KIL"}:
            queue.append(following)
    if queue:
        raise ValueError("Instruction limit reached; static graph is incomplete")
    return [instructions[key] for key in sorted(instructions)], sorted(external_edges)


def mmc3_writes(instructions):
    results = []
    for instruction in instructions:
        if instruction.mnemonic not in WRITE_MNEMONICS or instruction.mode not in {"abs", "absx", "absy"}:
            continue
        base = instruction.raw[1] | (instruction.raw[2] << 8)
        if base >= 0x8000:
            results.append({"pc": f"${instruction.address:04X}",
                            "file_offset": f"0x{instruction.file_offset:X}",
                            "bytes": " ".join(f"{byte:02X}" for byte in instruction.raw),
                            "instruction": f"{instruction.mnemonic} {instruction.operand}",
                            "address": f"${base:04X}" if instruction.mode == "abs" else None,
                            "address_range": None if instruction.mode == "abs" else f"${base:04X} + {instruction.mode[-1]}"})
    return results


def unresolved_mmc3_writes(instructions):
    results = []
    for instruction in instructions:
        if instruction.mnemonic not in WRITE_MNEMONICS:
            continue
        if instruction.mode in {"indx", "indy"}:
            reason = "indirect effective address is data-dependent"
        elif instruction.mode in {"absx", "absy"}:
            base = instruction.raw[1] | (instruction.raw[2] << 8)
            if base < 0x8000 and base + 0xFF < 0x8000:
                continue
            reason = "indexed effective address may reach mapper space"
        else:
            continue
        results.append({"pc": f"${instruction.address:04X}",
                        "file_offset": f"0x{instruction.file_offset:X}",
                        "bytes": " ".join(f"{byte:02X}" for byte in instruction.raw),
                        "instruction": f"{instruction.mnemonic} {instruction.operand}",
                        "reason": reason})
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("rom", type=Path)
    parser.add_argument("--entry", action="append", type=number,
                        help="CPU entry point; repeat to add roots (default: RESET/NMI/IRQ)")
    parser.add_argument("--mode", type=int, choices=(0, 1))
    parser.add_argument("--r6", type=number)
    parser.add_argument("--r7", type=number)
    parser.add_argument("--resolve", type=number, help="Resolve one CPU address to its physical PRG location")
    parser.add_argument("--limit", type=int, default=20000)
    args = parser.parse_args()
    try:
        rom = Rom.read(args.rom)
        state = (args.mode, args.r6, args.r7)
        if args.resolve is not None:
            mmc = Mmc3(rom)
            file_offset = cpu_to_file_offset(mmc, args.resolve, *state)
            prg_offset = file_offset - rom.prg_offset
            print(json.dumps({"cpu_address": f"${args.resolve:04X}",
                              "physical_bank": prg_offset // 8192,
                              "bank_offset": f"0x{prg_offset % 8192:X}",
                              "file_offset": f"0x{file_offset:X}"}, indent=2))
            return
        if any(value is not None for value in state):
            raise ValueError("--mode, --r6 and --r7 are used with --resolve")
        entries = args.entry or [0xFD8F, 0xFBBB, 0xFCD9]
        if any(not 0xE000 <= address <= 0xFFFF for address in entries):
            raise ValueError("Static control-flow traversal is limited to fixed bank 15 ($E000-$FFFF)")
        instructions, external_edges = walk_control_flow(rom, entries, args.mode, args.r6, args.r7, args.limit)
        result = {"entries": [f"${address:04X}" for address in entries],
                  "instructions": [instruction.to_dict() for instruction in instructions],
                  "mmc3_writes": mmc3_writes(instructions),
                  "unresolved_mmc3_writes": unresolved_mmc3_writes(instructions),
                  "indirect_jump_stops": [i.to_dict() for i in instructions if i.mnemonic == "JMP" and i.mode == "ind"],
                  "unmapped_or_nonfixed_edges": [f"${address:04X}" for address in external_edges]}
        print(json.dumps(result, indent=2))
    except (OSError, ValueError) as error:
        parser.exit(2, f"error: {error}\n")


if __name__ == "__main__":
    main()
