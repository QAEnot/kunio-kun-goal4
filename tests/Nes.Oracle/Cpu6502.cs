namespace Kunio.Nes.Oracle;

/// <summary>CPU bus seen by <see cref="Cpu6502"/>.</summary>
public interface ICpuBus
{
    byte Read(ushort address);
    void Write(ushort address, byte value);
}

/// <summary>Raised when the CPU decodes an opcode the oracle does not implement.</summary>
public sealed class UnsupportedOpcodeException : Exception
{
    public UnsupportedOpcodeException(byte opcode, ushort address)
        : base($"Unsupported opcode ${opcode:X2} at ${address:X4}")
    {
        Opcode = opcode;
        Address = address;
    }

    public byte Opcode { get; }
    public ushort Address { get; }
}

/// <summary>
/// Instruction-level model of the Ricoh 2A03 CPU (NMOS 6502 without decimal mode).
/// Reproduces architectural state and the CPU-visible write sequence, including
/// the read-modify-write double write. Cycle timing and dummy reads are not
/// modelled; this is a test oracle, not a full emulator.
/// </summary>
public sealed class Cpu6502
{
    public const byte FlagC = 0x01;
    public const byte FlagZ = 0x02;
    public const byte FlagI = 0x04;
    public const byte FlagD = 0x08;
    public const byte FlagB = 0x10;
    public const byte FlagU = 0x20;
    public const byte FlagV = 0x40;
    public const byte FlagN = 0x80;

    private readonly ICpuBus _bus;

    public Cpu6502(ICpuBus bus) => _bus = bus;

    public byte A { get; set; }
    public byte X { get; set; }
    public byte Y { get; set; }
    public byte S { get; set; } = 0xFD;
    public byte P { get; set; } = FlagI | FlagU;
    public ushort PC { get; set; }

    /// <summary>The extended instruction set of the T358 hack's emulator (E12.a, research/notes/T358.md). Off: NMOS 6502.</summary>
    public bool Extended { get; set; }

    /// <summary>The extra register of the extended instruction set.</summary>
    public byte Z { get; set; }

    /// <summary>Number of executed instructions (interrupt entries excluded).</summary>
    public long InstructionCount { get; private set; }

    public void Reset()
    {
        S = unchecked((byte)(S - 3));
        P |= FlagI;
        PC = ReadWord(0xFFFC);
    }

    /// <summary>Non-maskable interrupt entry.</summary>
    public void Nmi() => Interrupt(0xFFFA, fromBrk: false);

    /// <summary>
    /// IRQ entry. When <paramref name="force"/> is false the I flag is honoured.
    /// Trace replay forces entry because the trace proves it happened.
    /// </summary>
    public void Irq(bool force = false)
    {
        if (force || (P & FlagI) == 0)
        {
            Interrupt(0xFFFE, fromBrk: false);
        }
    }

    public void Step()
    {
        ushort opcodeAddress = PC;
        byte op = Fetch();
        InstructionCount++;
        if (Extended && StepExtended(op)) return;

        switch (op)
        {
            // ---- Loads / stores ----
            case 0xA9: A = SetNz(Fetch()); break;
            case 0xA5: A = SetNz(Read(Zp())); break;
            case 0xB5: A = SetNz(Read(ZpX())); break;
            case 0xAD: A = SetNz(Read(Abs())); break;
            case 0xBD: A = SetNz(Read(AbsX())); break;
            case 0xB9: A = SetNz(Read(AbsY())); break;
            case 0xA1: A = SetNz(Read(IndX())); break;
            case 0xB1: A = SetNz(Read(IndY())); break;

            case 0xA2: X = SetNz(Fetch()); break;
            case 0xA6: X = SetNz(Read(Zp())); break;
            case 0xB6: X = SetNz(Read(ZpY())); break;
            case 0xAE: X = SetNz(Read(Abs())); break;
            case 0xBE: X = SetNz(Read(AbsY())); break;

            case 0xA0: Y = SetNz(Fetch()); break;
            case 0xA4: Y = SetNz(Read(Zp())); break;
            case 0xB4: Y = SetNz(Read(ZpX())); break;
            case 0xAC: Y = SetNz(Read(Abs())); break;
            case 0xBC: Y = SetNz(Read(AbsX())); break;

            case 0x85: Write(Zp(), A); break;
            case 0x95: Write(ZpX(), A); break;
            case 0x8D: Write(Abs(), A); break;
            case 0x9D: Write(AbsX(), A); break;
            case 0x99: Write(AbsY(), A); break;
            case 0x81: Write(IndX(), A); break;
            case 0x91: Write(IndY(), A); break;

            case 0x86: Write(Zp(), X); break;
            case 0x96: Write(ZpY(), X); break;
            case 0x8E: Write(Abs(), X); break;

            case 0x84: Write(Zp(), Y); break;
            case 0x94: Write(ZpX(), Y); break;
            case 0x8C: Write(Abs(), Y); break;

            // ---- Transfers ----
            case 0xAA: X = SetNz(A); break;
            case 0xA8: Y = SetNz(A); break;
            case 0x8A: A = SetNz(X); break;
            case 0x98: A = SetNz(Y); break;
            case 0xBA: X = SetNz(S); break;
            case 0x9A: S = X; break;

            // ---- Stack ----
            case 0x48: Push(A); break;
            case 0x08: Push((byte)(P | FlagB | FlagU)); break;
            case 0x68: A = SetNz(Pull()); break;
            case 0x28: P = (byte)((Pull() & ~FlagB) | FlagU); break;

            // ---- Logic ----
            case 0x29: A = SetNz((byte)(A & Fetch())); break;
            case 0x25: A = SetNz((byte)(A & Read(Zp()))); break;
            case 0x35: A = SetNz((byte)(A & Read(ZpX()))); break;
            case 0x2D: A = SetNz((byte)(A & Read(Abs()))); break;
            case 0x3D: A = SetNz((byte)(A & Read(AbsX()))); break;
            case 0x39: A = SetNz((byte)(A & Read(AbsY()))); break;
            case 0x21: A = SetNz((byte)(A & Read(IndX()))); break;
            case 0x31: A = SetNz((byte)(A & Read(IndY()))); break;

            case 0x09: A = SetNz((byte)(A | Fetch())); break;
            case 0x05: A = SetNz((byte)(A | Read(Zp()))); break;
            case 0x15: A = SetNz((byte)(A | Read(ZpX()))); break;
            case 0x0D: A = SetNz((byte)(A | Read(Abs()))); break;
            case 0x1D: A = SetNz((byte)(A | Read(AbsX()))); break;
            case 0x19: A = SetNz((byte)(A | Read(AbsY()))); break;
            case 0x01: A = SetNz((byte)(A | Read(IndX()))); break;
            case 0x11: A = SetNz((byte)(A | Read(IndY()))); break;

            case 0x49: A = SetNz((byte)(A ^ Fetch())); break;
            case 0x45: A = SetNz((byte)(A ^ Read(Zp()))); break;
            case 0x55: A = SetNz((byte)(A ^ Read(ZpX()))); break;
            case 0x4D: A = SetNz((byte)(A ^ Read(Abs()))); break;
            case 0x5D: A = SetNz((byte)(A ^ Read(AbsX()))); break;
            case 0x59: A = SetNz((byte)(A ^ Read(AbsY()))); break;
            case 0x41: A = SetNz((byte)(A ^ Read(IndX()))); break;
            case 0x51: A = SetNz((byte)(A ^ Read(IndY()))); break;

            case 0x24: Bit(Read(Zp())); break;
            case 0x2C: Bit(Read(Abs())); break;

            // ---- Arithmetic ----
            case 0x69: Adc(Fetch()); break;
            case 0x65: Adc(Read(Zp())); break;
            case 0x75: Adc(Read(ZpX())); break;
            case 0x6D: Adc(Read(Abs())); break;
            case 0x7D: Adc(Read(AbsX())); break;
            case 0x79: Adc(Read(AbsY())); break;
            case 0x61: Adc(Read(IndX())); break;
            case 0x71: Adc(Read(IndY())); break;

            case 0xE9: Sbc(Fetch()); break;
            case 0xE5: Sbc(Read(Zp())); break;
            case 0xF5: Sbc(Read(ZpX())); break;
            case 0xED: Sbc(Read(Abs())); break;
            case 0xFD: Sbc(Read(AbsX())); break;
            case 0xF9: Sbc(Read(AbsY())); break;
            case 0xE1: Sbc(Read(IndX())); break;
            case 0xF1: Sbc(Read(IndY())); break;

            case 0xC9: Compare(A, Fetch()); break;
            case 0xC5: Compare(A, Read(Zp())); break;
            case 0xD5: Compare(A, Read(ZpX())); break;
            case 0xCD: Compare(A, Read(Abs())); break;
            case 0xDD: Compare(A, Read(AbsX())); break;
            case 0xD9: Compare(A, Read(AbsY())); break;
            case 0xC1: Compare(A, Read(IndX())); break;
            case 0xD1: Compare(A, Read(IndY())); break;

            case 0xE0: Compare(X, Fetch()); break;
            case 0xE4: Compare(X, Read(Zp())); break;
            case 0xEC: Compare(X, Read(Abs())); break;

            case 0xC0: Compare(Y, Fetch()); break;
            case 0xC4: Compare(Y, Read(Zp())); break;
            case 0xCC: Compare(Y, Read(Abs())); break;

            // ---- Increments / decrements ----
            case 0xE6: Modify(Zp(), v => SetNz(unchecked((byte)(v + 1)))); break;
            case 0xF6: Modify(ZpX(), v => SetNz(unchecked((byte)(v + 1)))); break;
            case 0xEE: Modify(Abs(), v => SetNz(unchecked((byte)(v + 1)))); break;
            case 0xFE: Modify(AbsX(), v => SetNz(unchecked((byte)(v + 1)))); break;
            case 0xC6: Modify(Zp(), v => SetNz(unchecked((byte)(v - 1)))); break;
            case 0xD6: Modify(ZpX(), v => SetNz(unchecked((byte)(v - 1)))); break;
            case 0xCE: Modify(Abs(), v => SetNz(unchecked((byte)(v - 1)))); break;
            case 0xDE: Modify(AbsX(), v => SetNz(unchecked((byte)(v - 1)))); break;

            case 0xE8: X = SetNz(unchecked((byte)(X + 1))); break;
            case 0xCA: X = SetNz(unchecked((byte)(X - 1))); break;
            case 0xC8: Y = SetNz(unchecked((byte)(Y + 1))); break;
            case 0x88: Y = SetNz(unchecked((byte)(Y - 1))); break;

            // ---- Shifts ----
            case 0x0A: A = Asl(A); break;
            case 0x06: Modify(Zp(), Asl); break;
            case 0x16: Modify(ZpX(), Asl); break;
            case 0x0E: Modify(Abs(), Asl); break;
            case 0x1E: Modify(AbsX(), Asl); break;

            case 0x4A: A = Lsr(A); break;
            case 0x46: Modify(Zp(), Lsr); break;
            case 0x56: Modify(ZpX(), Lsr); break;
            case 0x4E: Modify(Abs(), Lsr); break;
            case 0x5E: Modify(AbsX(), Lsr); break;

            case 0x2A: A = Rol(A); break;
            case 0x26: Modify(Zp(), Rol); break;
            case 0x36: Modify(ZpX(), Rol); break;
            case 0x2E: Modify(Abs(), Rol); break;
            case 0x3E: Modify(AbsX(), Rol); break;

            case 0x6A: A = Ror(A); break;
            case 0x66: Modify(Zp(), Ror); break;
            case 0x76: Modify(ZpX(), Ror); break;
            case 0x6E: Modify(Abs(), Ror); break;
            case 0x7E: Modify(AbsX(), Ror); break;

            // ---- Jumps / calls ----
            case 0x4C: PC = Abs(); break;
            case 0x6C:
            {
                ushort ptr = Abs();
                // 6502 page-wrap bug: the high byte is fetched from the same page.
                ushort hiAddr = (ushort)((ptr & 0xFF00) | ((ptr + 1) & 0x00FF));
                PC = (ushort)(Read(ptr) | (Read(hiAddr) << 8));
                break;
            }
            case 0x20:
            {
                ushort target = Abs();
                ushort ret = unchecked((ushort)(PC - 1));
                Push((byte)(ret >> 8));
                Push((byte)ret);
                PC = target;
                break;
            }
            case 0x60:
            {
                byte lo = Pull();
                byte hi = Pull();
                PC = unchecked((ushort)(((hi << 8) | lo) + 1));
                break;
            }
            case 0x40:
            {
                P = (byte)((Pull() & ~FlagB) | FlagU);
                byte lo = Pull();
                byte hi = Pull();
                PC = (ushort)((hi << 8) | lo);
                break;
            }
            case 0x00:
                PC++;
                Interrupt(0xFFFE, fromBrk: true);
                break;

            // ---- Branches ----
            case 0x10: Branch((P & FlagN) == 0); break;
            case 0x30: Branch((P & FlagN) != 0); break;
            case 0x50: Branch((P & FlagV) == 0); break;
            case 0x70: Branch((P & FlagV) != 0); break;
            case 0x90: Branch((P & FlagC) == 0); break;
            case 0xB0: Branch((P & FlagC) != 0); break;
            case 0xD0: Branch((P & FlagZ) == 0); break;
            case 0xF0: Branch((P & FlagZ) != 0); break;

            // ---- Flags ----
            case 0x18: P &= unchecked((byte)~FlagC); break;
            case 0x38: P |= FlagC; break;
            case 0x58: P &= unchecked((byte)~FlagI); break;
            case 0x78: P |= FlagI; break;
            case 0xB8: P &= unchecked((byte)~FlagV); break;
            case 0xD8: P &= unchecked((byte)~FlagD); break;
            case 0xF8: P |= FlagD; break;

            // ---- NOPs (official and unofficial) ----
            case 0xEA:
            case 0x1A: case 0x3A: case 0x5A: case 0x7A: case 0xDA: case 0xFA:
                break;
            case 0x80: case 0x82: case 0x89: case 0xC2: case 0xE2:
                Fetch();
                break;
            case 0x04: case 0x44: case 0x64:
                Read(Zp());
                break;
            case 0x14: case 0x34: case 0x54: case 0x74: case 0xD4: case 0xF4:
                Read(ZpX());
                break;
            case 0x0C:
                Read(Abs());
                break;
            case 0x1C: case 0x3C: case 0x5C: case 0x7C: case 0xDC: case 0xFC:
                Read(AbsX());
                break;

            default:
                PC = opcodeAddress;
                InstructionCount--;
                throw new UnsupportedOpcodeException(op, opcodeAddress);
        }
    }

    // Opcodes that differ in the extended table, as read from the emulator (T358.md). Cycle timing is not modelled.
    private bool StepExtended(byte op)
    {
        switch (op)
        {
            case 0x02: Z = SetNz(A); return true;
            case 0x12: A = SetNz(Z); return true;
            case 0x80: Push(Z); return true;
            case 0x1A: case 0x3A: case 0x5A: case 0x7A: Z = SetNz(Pull()); return true;
            case 0xDA: case 0xFA: Z = SetNz(unchecked((byte)(Z + 1))); return true;
            case 0xFB: Z = SetNz(unchecked((byte)(Z - 1))); return true;

            case 0xA3: Z = SetNz(Fetch()); return true;
            case 0xA7: Z = SetNz(Read(Zp())); return true;
            case 0xAB: Z = SetNz(Read(ZpX())); return true;
            case 0xAF: Z = SetNz(Read(ZpY())); return true;
            case 0x22: Z = SetNz(Read(Abs())); return true;
            case 0xB2: Z = SetNz(Read(AbsX())); return true;
            case 0xB3: Z = SetNz(Read(AbsY())); return true;

            case 0x82: Write(Zp(), Z); return true;
            case 0x83: Write(ZpX(), Z); return true;
            case 0x8F: Write(ZpY(), Z); return true;
            case 0x62: case 0x72: case 0x92: Write(Abs(), Z); return true;
            case 0x93: Write(AbsX(), Z); return true;
            case 0x97: Write(AbsY(), Z); return true;

            case 0xB7: A = SetNz(Read(ZpZ())); return true;
            case 0xBF: X = SetNz(Read(ZpZ())); return true;
            case 0x42: Y = SetNz(Read(ZpZ())); return true;
            case 0x87: Write(ZpZ(), A); return true;
            case 0x89: Write(ZpZ(), X); return true;
            case 0x8B: Write(ZpZ(), Y); return true;
            case 0xBB: A = SetNz(Read(AbsZ())); return true;
            case 0x32: X = SetNz(Read(AbsZ())); return true;
            case 0x52: Y = SetNz(Read(AbsZ())); return true;
            case 0x9B: Write(AbsZ(), A); return true;
            case 0x9C: Write(AbsZ(), X); return true;
            case 0x9E: Write(AbsZ(), Y); return true;

            case 0xC3: Adc(Read(AbsZ())); return true;
            case 0xD3: Sbc(Read(AbsZ())); return true;
            case 0xC7: Compare(A, Read(AbsZ())); return true;
            case 0xD7: Compare(X, Read(AbsZ())); return true;
            case 0xDB: A = SetNz((byte)(A & Read(AbsZ()))); return true;
            case 0xDF: A = SetNz((byte)(A | Read(AbsZ()))); return true;
            case 0xCF: Modify(AbsZ(), v => SetNz(unchecked((byte)(v - 1)))); return true;
            case 0xEF: Modify(AbsZ(), v => SetNz(unchecked((byte)(v + 1)))); return true;

            case 0x04: Y = SetNz(unchecked((byte)(Y + Fetch()))); return true;
            case 0x0F: X = SetNz(unchecked((byte)(X + Fetch()))); return true;
            case 0x07: Compare(Z, Fetch()); return true;
            case 0xD2: case 0xF2: A = SetNz(unchecked((byte)(A * Fetch()))); return true;
            case 0xF3: A = SetNz((byte)(A / Fetch())); return true;
            default: return false;
        }
    }

    // ---- Helpers ----

    private byte Read(ushort address) => _bus.Read(address);

    private void Write(ushort address, byte value) => _bus.Write(address, value);

    private ushort ReadWord(ushort address) =>
        (ushort)(Read(address) | (Read(unchecked((ushort)(address + 1))) << 8));

    private byte Fetch() => Read(PC++);

    private ushort FetchWord()
    {
        byte lo = Fetch();
        byte hi = Fetch();
        return (ushort)(lo | (hi << 8));
    }

    private ushort Zp() => Fetch();

    private ushort ZpX() => unchecked((byte)(Fetch() + X));

    private ushort ZpY() => unchecked((byte)(Fetch() + Y));

    private ushort ZpZ() => unchecked((byte)(Fetch() + Z));

    private ushort AbsZ() => unchecked((ushort)(FetchWord() + Z));

    private ushort Abs() => FetchWord();

    private ushort AbsX() => unchecked((ushort)(FetchWord() + X));

    private ushort AbsY() => unchecked((ushort)(FetchWord() + Y));

    private ushort IndX()
    {
        byte zp = unchecked((byte)(Fetch() + X));
        return (ushort)(Read(zp) | (Read(unchecked((byte)(zp + 1))) << 8));
    }

    private ushort IndY()
    {
        byte zp = Fetch();
        ushort baseAddr = (ushort)(Read(zp) | (Read(unchecked((byte)(zp + 1))) << 8));
        return unchecked((ushort)(baseAddr + Y));
    }

    private void Push(byte value)
    {
        Write((ushort)(0x0100 | S), value);
        S = unchecked((byte)(S - 1));
    }

    private byte Pull()
    {
        S = unchecked((byte)(S + 1));
        return Read((ushort)(0x0100 | S));
    }

    private void Interrupt(ushort vector, bool fromBrk)
    {
        Push((byte)(PC >> 8));
        Push((byte)PC);
        byte pushed = (byte)(P | FlagU);
        pushed = fromBrk ? (byte)(pushed | FlagB) : (byte)(pushed & ~FlagB);
        Push(pushed);
        P |= FlagI;
        PC = ReadWord(vector);
    }

    private byte SetNz(byte value)
    {
        P = (byte)(P & ~(FlagN | FlagZ));
        if (value == 0) P |= FlagZ;
        P |= (byte)(value & FlagN);
        return value;
    }

    private void SetFlag(byte flag, bool on) => P = on ? (byte)(P | flag) : (byte)(P & ~flag);

    private void Adc(byte value)
    {
        // The 2A03 has no decimal mode: D is ignored.
        int sum = A + value + (P & FlagC);
        SetFlag(FlagC, sum > 0xFF);
        SetFlag(FlagV, ((~(A ^ value)) & (A ^ sum) & 0x80) != 0);
        A = SetNz((byte)sum);
    }

    private void Sbc(byte value) => Adc((byte)~value);

    private void Compare(byte register, byte value)
    {
        SetFlag(FlagC, register >= value);
        SetNz(unchecked((byte)(register - value)));
    }

    private void Bit(byte value)
    {
        SetFlag(FlagZ, (A & value) == 0);
        P = (byte)((P & ~(FlagN | FlagV)) | (value & (FlagN | FlagV)));
    }

    private byte Asl(byte v)
    {
        SetFlag(FlagC, (v & 0x80) != 0);
        return SetNz((byte)(v << 1));
    }

    private byte Lsr(byte v)
    {
        SetFlag(FlagC, (v & 0x01) != 0);
        return SetNz((byte)(v >> 1));
    }

    private byte Rol(byte v)
    {
        int carryIn = P & FlagC;
        SetFlag(FlagC, (v & 0x80) != 0);
        return SetNz((byte)((v << 1) | carryIn));
    }

    private byte Ror(byte v)
    {
        int carryIn = (P & FlagC) << 7;
        SetFlag(FlagC, (v & 0x01) != 0);
        return SetNz((byte)((v >> 1) | carryIn));
    }

    /// <summary>Read-modify-write: the 6502 writes the unmodified value before the result.</summary>
    private void Modify(ushort address, Func<byte, byte> operation)
    {
        byte value = Read(address);
        Write(address, value);
        Write(address, operation(value));
    }

    private void Branch(bool taken)
    {
        sbyte offset = unchecked((sbyte)Fetch());
        if (taken)
        {
            PC = unchecked((ushort)(PC + offset));
        }
    }
}
