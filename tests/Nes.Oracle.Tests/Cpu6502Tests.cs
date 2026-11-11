using Kunio.Nes.Oracle;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>Flat 64 KiB memory for synthetic CPU tests (no mapper).</summary>
internal sealed class FlatBus : ICpuBus
{
    public byte[] Memory { get; } = new byte[0x10000];
    public List<BusWrite> Writes { get; } = new();

    public byte Read(ushort address) => Memory[address];

    public void Write(ushort address, byte value)
    {
        Writes.Add(new BusWrite(address, value));
        Memory[address] = value;
    }

    public void Load(ushort address, params byte[] bytes) => bytes.CopyTo(Memory, address);
}

public class Cpu6502Tests
{
    private static (Cpu6502 Cpu, FlatBus Bus) Setup(params byte[] program)
    {
        var bus = new FlatBus();
        bus.Load(0x0200, program);
        var cpu = new Cpu6502(bus) { PC = 0x0200, S = 0xFD, P = Cpu6502.FlagU };
        return (cpu, bus);
    }

    [Fact]
    public void AdcMatchesSignedAndUnsignedReferenceForAllInputs()
    {
        var (cpu, bus) = Setup(0x69, 0x00); // ADC #imm
        for (int a = 0; a < 256; a++)
        for (int v = 0; v < 256; v++)
        for (int c = 0; c < 2; c++)
        {
            bus.Memory[0x0201] = (byte)v;
            cpu.PC = 0x0200;
            cpu.A = (byte)a;
            cpu.P = (byte)(Cpu6502.FlagU | c);
            cpu.Step();

            int unsignedSum = a + v + c;
            int signedSum = (sbyte)a + (sbyte)v + c;
            Assert.Equal((byte)unsignedSum, cpu.A);
            Assert.Equal(unsignedSum > 0xFF, (cpu.P & Cpu6502.FlagC) != 0);
            Assert.Equal(signedSum is < -128 or > 127, (cpu.P & Cpu6502.FlagV) != 0);
            Assert.Equal((byte)unsignedSum == 0, (cpu.P & Cpu6502.FlagZ) != 0);
            Assert.Equal(((byte)unsignedSum & 0x80) != 0, (cpu.P & Cpu6502.FlagN) != 0);
        }
    }

    [Fact]
    public void SbcMatchesSignedAndUnsignedReferenceForAllInputs()
    {
        var (cpu, bus) = Setup(0xE9, 0x00); // SBC #imm
        for (int a = 0; a < 256; a++)
        for (int v = 0; v < 256; v++)
        for (int c = 0; c < 2; c++)
        {
            bus.Memory[0x0201] = (byte)v;
            cpu.PC = 0x0200;
            cpu.A = (byte)a;
            cpu.P = (byte)(Cpu6502.FlagU | c);
            cpu.Step();

            int borrow = 1 - c;
            int unsignedDiff = a - v - borrow;
            int signedDiff = (sbyte)a - (sbyte)v - borrow;
            Assert.Equal((byte)unsignedDiff, cpu.A);
            Assert.Equal(unsignedDiff >= 0, (cpu.P & Cpu6502.FlagC) != 0);
            Assert.Equal(signedDiff is < -128 or > 127, (cpu.P & Cpu6502.FlagV) != 0);
        }
    }

    [Fact]
    public void DecimalFlagIsIgnoredBy2A03()
    {
        var (cpu, _) = Setup(0xF8, 0x69, 0x09); // SED; ADC #$09
        cpu.A = 0x09;
        cpu.Step();
        cpu.Step();
        Assert.Equal(0x12, cpu.A);
    }

    [Fact]
    public void ReadModifyWriteWritesOldValueThenResult()
    {
        var (cpu, bus) = Setup(0xE6, 0x10); // INC $10
        bus.Memory[0x10] = 0x7F;
        cpu.Step();
        Assert.Equal(new[] { new BusWrite(0x10, 0x7F), new BusWrite(0x10, 0x80) }, bus.Writes);
        Assert.NotEqual(0, cpu.P & Cpu6502.FlagN);
    }

    [Fact]
    public void ZeroPageIndexedAddressingWrapsWithinPageZero()
    {
        var (cpu, bus) = Setup(0xB5, 0xFF); // LDA $FF,X
        bus.Memory[0x0001] = 0x42;
        bus.Memory[0x0101] = 0x99;
        cpu.X = 0x02;
        cpu.Step();
        Assert.Equal(0x42, cpu.A);
    }

    [Fact]
    public void IndirectIndexedPointerWrapsWithinPageZero()
    {
        var (cpu, bus) = Setup(0xB1, 0xFF); // LDA ($FF),Y
        bus.Memory[0x00FF] = 0x00;
        bus.Memory[0x0000] = 0x03; // high byte from $00, not $100
        bus.Memory[0x0305] = 0x5A;
        cpu.Y = 0x05;
        cpu.Step();
        Assert.Equal(0x5A, cpu.A);
    }

    [Fact]
    public void IndirectJumpHasPageWrapBug()
    {
        var (cpu, bus) = Setup(0x6C, 0xFF, 0x03); // JMP ($03FF)
        bus.Memory[0x03FF] = 0x34;
        bus.Memory[0x0300] = 0x12; // used instead of $0400
        bus.Memory[0x0400] = 0x99;
        cpu.Step();
        Assert.Equal(0x1234, cpu.PC);
    }

    [Fact]
    public void JsrPushesReturnMinusOneAndRtsReturns()
    {
        var (cpu, bus) = Setup(0x20, 0x00, 0x03); // JSR $0300
        bus.Load(0x0300, 0x60); // RTS
        cpu.Step();
        Assert.Equal(0x0300, cpu.PC);
        Assert.Equal(new[] { new BusWrite(0x01FD, 0x02), new BusWrite(0x01FC, 0x02) }, bus.Writes);
        cpu.Step();
        Assert.Equal(0x0203, cpu.PC);
        Assert.Equal(0xFD, cpu.S);
    }

    [Fact]
    public void BrkPushesBreakFlagButNmiDoesNot()
    {
        var (cpu, bus) = Setup(0x00, 0xEA);
        bus.Load(0xFFFE, 0x00, 0x04);
        bus.Load(0xFFFA, 0x00, 0x05);
        cpu.P = Cpu6502.FlagU | Cpu6502.FlagC;

        cpu.Step();
        Assert.Equal(0x0400, cpu.PC);
        Assert.Equal(new BusWrite(0x01FB, 0x31), bus.Writes[2]); // U|B|C
        Assert.Equal(new BusWrite(0x01FC, 0x02), bus.Writes[1]); // return skips padding byte

        bus.Writes.Clear();
        cpu.P = Cpu6502.FlagU | Cpu6502.FlagC;
        cpu.Nmi();
        Assert.Equal(0x0500, cpu.PC);
        Assert.Equal(0x21, bus.Writes[2].Value); // U|C, no B
        Assert.NotEqual(0, cpu.P & Cpu6502.FlagI);
    }

    [Fact]
    public void PlpIgnoresBreakBit()
    {
        var (cpu, bus) = Setup(0x28); // PLP
        bus.Memory[0x01FE] = 0xFF;
        cpu.Step();
        Assert.Equal(0xEF, cpu.P);
    }

    [Fact]
    public void BranchBackwardCrossesPage()
    {
        var bus = new FlatBus();
        bus.Load(0x0300, 0xD0, 0xFC); // BNE -4
        var cpu = new Cpu6502(bus) { PC = 0x0300, P = Cpu6502.FlagU };
        cpu.Step();
        Assert.Equal(0x02FE, cpu.PC);
    }

    [Fact]
    public void RorShiftsCarryIntoBit7()
    {
        var (cpu, _) = Setup(0x6A); // ROR A
        cpu.A = 0x01;
        cpu.P = Cpu6502.FlagU | Cpu6502.FlagC;
        cpu.Step();
        Assert.Equal(0x80, cpu.A);
        Assert.NotEqual(0, cpu.P & Cpu6502.FlagC);
        Assert.NotEqual(0, cpu.P & Cpu6502.FlagN);
    }

    [Fact]
    public void CompareSetsCarryWhenRegisterNotLess()
    {
        var (cpu, _) = Setup(0xC9, 0x40, 0xC9, 0x41); // CMP #$40; CMP #$41
        cpu.A = 0x40;
        cpu.Step();
        Assert.Equal(Cpu6502.FlagC | Cpu6502.FlagZ, cpu.P & (Cpu6502.FlagC | Cpu6502.FlagZ));
        cpu.Step();
        Assert.Equal(0, cpu.P & Cpu6502.FlagC);
    }

    [Fact]
    public void UnsupportedOpcodeThrowsAndKeepsPc()
    {
        var (cpu, _) = Setup(0x02); // KIL
        var ex = Assert.Throws<UnsupportedOpcodeException>(cpu.Step);
        Assert.Equal(0x02, ex.Opcode);
        Assert.Equal(0x0200, cpu.PC);
    }
}
