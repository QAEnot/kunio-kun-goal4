using Kunio.Nes.Oracle;

internal sealed class DecisionTrace(NesBus bus) : ICpuBus
{
    private ushort pc;
    private readonly List<(ushort Site, byte Index)> reads = new();
    private byte y;
    public static string Queue(ReadOnlySpan<byte> ram) =>
        $"{ram[0x59]:X2}/{ram[0x5A]:X2} heads {ram[0x693]:X2}{ram[0x6B6]:X2}{ram[0x6D9]:X2} count {ram[0x5F0]} slot0 {ram[0x5EC]:X2}";

    public byte Read(ushort address)
    {
        if (address == 0x5EC) reads.Add((pc, y));
        return bus.Read(address);
    }

    public void Write(ushort address, byte value) => bus.Write(address, value);

    public static void Compare(byte[] before, byte other, ushort seed, int step)
    {
        var rom = LocalAssets.Rom ?? throw new InvalidOperationException(LocalAssets.MissingRomReason);
        int player = before[0x4D6];
        Console.WriteLine($"seed {seed} step {step} isolated carrier {player} prior order {before[0x65C+player]:X2}");
        // Isolate 03:8AC8. The original does not have the Hard speed overrides.
        // Use two separate oracle buses, changing only the first footprint's low byte.
        foreach (byte value in new[] { before[0x5EC], other })
        {
            var bus = new NesBus(rom);
            var trace = new DecisionTrace(bus);
            bus.LoadRam(before.AsSpan(0, 2048));
            bus.Mapper.SetState(0, 6, 7);
            bus.PokeRam(0x5EC, value);
            bus.PokeRam(0x1FD, 255);
            bus.PokeRam(0x1FC, 255);
            var cpu = new Cpu6502(trace) { PC = 0x8AC8, X = (byte)player, S = 0xFB };
            for (int i = 0; cpu.PC != 0; i++)
            {
                if (i > 10000) throw new InvalidDataException("Carrier did not return");
                trace.pc = cpu.PC;
                trace.y = cpu.Y;
                cpu.Step();
            }
            if (bus.UnknownRead) throw new InvalidDataException("Unknown oracle read");
            string sites = string.Join(",", trace.reads.Select(p => $"{p.Site:X4} Y={p.Index:X2}"));
            Console.WriteLine($"read={sites} val={value:X2} action={bus.Ram[0x479+player]:X2} dir={bus.Ram[0x4B0+player]:X2}");
        }
    }
}
