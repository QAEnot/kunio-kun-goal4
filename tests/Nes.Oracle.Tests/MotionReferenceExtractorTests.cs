using Kunio.Nes.Oracle;

namespace Kunio.Nes.Oracle.Tests;

public class MotionReferenceExtractorTests
{
    private static (NesRomImage Rom, List<TraceExec> Trace) Fixture(byte[]? program = null, Action<NesBus>? initialize = null)
    {
        // Synthetic original program: JSR entry; LDA $0314,X; STA $0513; JMP return; RTS.
        byte[] image = new byte[16 + 0x20000];
        image[0] = (byte)'N'; image[1] = (byte)'E'; image[2] = (byte)'S'; image[3] = 0x1A;
        image[4] = 8; image[6] = 0x40;
        new byte[] { 0x20, 0x95, 0x9B, 0xEA }.CopyTo(image, 16 + 0x18100);
        (program ?? new byte[] { 0xBD, 0x14, 0x03, 0x8D, 0x13, 0x05, 0x4C, 0xC8, 0x9C }).CopyTo(image, 16 + 0x19B95);
        image[16 + 0x19CC8] = 0x60;
        var rom = NesRomImage.Parse(image);
        var bus = new NesBus(rom) { RecordWrites = true };
        bus.Mapper.SetState(0, 12, 13);
        bus.LoadRam(new byte[0x800]);
        bus.PokeRam(0x316, 0xAB);
        initialize?.Invoke(bus);
        var cpu = new Cpu6502(bus) { PC = 0x8100, X = 2 };
        var trace = new List<TraceExec>();
        for (int i = 0; i < 64; i++)
        {
            var row = new TraceExec(i + 2, 0, cpu.PC, cpu.A, cpu.X, cpu.Y, cpu.S, cpu.P,
                i + 1, bus.Mapper.PrgOffset(cpu.PC), new List<BusWrite>());
            bus.Writes.Clear();
            if (i > 0 && cpu.PC == 0x8103)
            {
                trace.Add(row);
                return (rom, trace);
            }
            cpu.Step();
            row.Writes.AddRange(bus.Writes);
            trace.Add(row);
        }
        throw new InvalidOperationException("Synthetic fixture did not return.");
    }

    [Fact]
    public void RecoversReadInputsWithoutMarkingOtherRamKnown()
    {
        var (rom, trace) = Fixture();
        MotionReferenceReport report = MotionReferenceExtractor.Extract(rom, trace);
        MotionReference call = Assert.Single(report.Calls);
        Assert.Empty(report.Excluded);
        Assert.Equal(0xAB, call.InitialRam[0x316]);
        Assert.True(call.KnownRam[0x316]);
        Assert.False(call.KnownRam[0x317]);
        Assert.False(call.KnownRam[0x513]); // First observed as a write, not an input.
        MotionReferenceExtractor.Verify(rom, call);
    }

    [Fact]
    public void RecoversArithmeticOperandsAndRmwOldValuesBeforeTheirMutation()
    {
        var (rom, trace) = Fixture(new byte[]
        {
            0xA9, 0x10,       // LDA #$10
            0x7D, 0x01, 0x03, // ADC $0301,X
            0xFD, 0x04, 0x04, // SBC $0404,X
            0xDE, 0x27, 0x03, // DEC $0327,X
            0x0E, 0x00, 0x06, // ASL $0600
            0x2E, 0xFF, 0x05, // ROL $05FF
            0x4C, 0xC8, 0x9C, // JMP return
        }, bus =>
        {
            bus.PokeRam(0x303, 0xF0);
            bus.PokeRam(0x406, 0x21);
            bus.PokeRam(0x329, 0);
            bus.PokeRam(0x600, 0x81);
            bus.PokeRam(0x5FF, 0x42);
        });
        MotionReference call = Assert.Single(MotionReferenceExtractor.Extract(rom, trace).Calls);
        Assert.Equal(0xF0, call.InitialRam[0x303]);
        Assert.Equal(0x21, call.InitialRam[0x406]);
        Assert.True(call.KnownRam[0x329]);
        Assert.Equal(0, call.InitialRam[0x329]);
        Assert.Equal(0x81, call.InitialRam[0x600]);
        Assert.Equal(0x42, call.InitialRam[0x5FF]);
        MotionReferenceExtractor.Verify(rom, call);
    }

    [Fact]
    public void RejectsTruncationAndMissingCallerInsteadOfCreatingPartialReference()
    {
        var (rom, trace) = Fixture();
        MotionReferenceReport truncated = MotionReferenceExtractor.Extract(rom, trace.Take(4).ToArray());
        Assert.Empty(truncated.Calls);
        Assert.Single(truncated.Excluded);
        MotionReferenceReport noCaller = MotionReferenceExtractor.Extract(rom, trace.Skip(1).ToArray());
        Assert.Empty(noCaller.Calls);
        Assert.Single(noCaller.Excluded);
    }

    [Fact]
    public void StrictReplayFailsOnUnknownInputAndCorruptedIntermediateSnapshot()
    {
        var (rom, trace) = Fixture();
        MotionReference call = Assert.Single(MotionReferenceExtractor.Extract(rom, trace).Calls);
        call.KnownRam[0x316] = false;
        Assert.Throws<InvalidDataException>(() => MotionReferenceExtractor.Verify(rom, call));
        call.KnownRam[0x316] = true;
        TraceExec[] corrupted = call.Body.ToArray();
        corrupted[1] = corrupted[1] with { X = 3 };
        Assert.Throws<InvalidDataException>(() => MotionReferenceExtractor.Verify(rom, call with { Body = corrupted }));
    }

    [Fact]
    public void RejectsInterruptAndInstructionIdGaps()
    {
        var (rom, trace) = Fixture();
        TraceExec[] interrupted = trace.ToArray();
        interrupted[2] = interrupted[2] with { Pc = 0xFFF1, PrgOffset = 0x1FFF1 };
        Assert.Empty(MotionReferenceExtractor.Extract(rom, interrupted).Calls);
        TraceExec[] gap = trace.ToArray();
        gap[2] = gap[2] with { InstructionId = 999 };
        Assert.Empty(MotionReferenceExtractor.Extract(rom, gap).Calls);
    }
}
