using System.IO.Compression;
using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>E12.a: the extended CPU (synthetic code) and the T358 boot (private ROM, skipped when absent).</summary>
public sealed class T358Tests
{
    private sealed class FlatBus : ICpuBus
    {
        public readonly byte[] Memory = new byte[0x10000];
        public byte Read(ushort address) => Memory[address];
        public void Write(ushort address, byte value) => Memory[address] = value;
    }

    private static Cpu6502 Run(FlatBus bus, int steps, params byte[] code)
    {
        code.CopyTo(bus.Memory, 0x8000);
        var cpu = new Cpu6502(bus) { PC = 0x8000, Extended = true };
        for (int i = 0; i < steps; i++) cpu.Step();
        return cpu;
    }

    [Fact]
    public void MultiplyAndDivideUseTheLowByte()
    {
        Assert.Equal(0x10, Run(new FlatBus(), 2, 0xA9, 0x11, 0xF2, 0x10).A);            // $11 x $10 = $110
        Cpu6502 d = Run(new FlatBus(), 2, 0xA9, 0x64, 0xF3, 0x0A);
        Assert.Equal(10, d.A);
        Cpu6502 zero = Run(new FlatBus(), 2, 0xA9, 0x05, 0xF3, 0x0A);
        Assert.Equal(Cpu6502.FlagZ, (byte)(zero.P & (Cpu6502.FlagZ | Cpu6502.FlagN)));
    }

    [Fact]
    public void ZRegisterLoadsStoresIndexesAndCompares()
    {
        var bus = new FlatBus();
        bus.Memory[0x0605] = 0x77;
        // LDA #5, TAZ, LDA $0600,Z, STA $10,Z, INZ, PHZ, LDZ #0, PLZ, STZ $20
        Cpu6502 cpu = Run(bus, 9, 0xA9, 5, 0x02, 0xBB, 0x00, 0x06, 0x87, 0x10, 0xFA, 0x80, 0xA3, 0x00, 0x1A, 0x82, 0x20);
        Assert.Equal(0x77, cpu.A);
        Assert.Equal(0x77, bus.Memory[0x15]);
        Assert.Equal(6, cpu.Z);
        Assert.Equal(6, bus.Memory[0x20]);
        Cpu6502 c = Run(new FlatBus(), 2, 0xA3, 0x12, 0x07, 0x12);
        Assert.Equal(Cpu6502.FlagC | Cpu6502.FlagZ, c.P & (Cpu6502.FlagC | Cpu6502.FlagZ | Cpu6502.FlagN));
    }

    [Fact]
    public void ImmediateAddToIndexKeepsCarry()
    {
        Cpu6502 cpu = Run(new FlatBus(), 4, 0x38, 0xA2, 0xF0, 0x0F, 0x20, 0x04, 0x03);
        Assert.Equal(0x10, cpu.X);
        Assert.Equal(3, cpu.Y);
        Assert.NotEqual(0, cpu.P & Cpu6502.FlagC);
    }

    [Fact]
    public void NormalModeKeepsTheUnofficialNops()
    {
        var bus = new FlatBus();
        new byte[] { 0x1A, 0x80, 0x33, 0x04, 0x10 }.CopyTo(bus.Memory, 0x8000);
        var cpu = new Cpu6502(bus) { PC = 0x8000 };
        for (int i = 0; i < 3; i++) cpu.Step();
        Assert.Equal(0x8005, cpu.PC);
        Assert.Equal(0, cpu.Y);
        bus.Memory[0x8005] = 0x22;
        Assert.Throws<UnsupportedOpcodeException>(() => cpu.Step());
    }

    /// <summary>KUNIO_T358_OUT = a folder for frames (artifacts/, private) and the log.</summary>
    [SkippableFact]
    public void BootReachesAScreen()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        var m = new T358Machine(File.ReadAllBytes(path)) { Tracing = Environment.GetEnvironmentVariable("KUNIO_T358_OUT") != null, HideSprites = Environment.GetEnvironmentVariable("KUNIO_T358_NOSPRITES") != null };
        if (Environment.GetEnvironmentVariable("KUNIO_T358_APU") != null) m.ApuLog = new List<string>();
        if (int.TryParse(Environment.GetEnvironmentVariable("KUNIO_T358_WATCH"), System.Globalization.NumberStyles.HexNumber, null, out int watch)) m.WatchAddress = watch;
        string? folder = Environment.GetEnvironmentVariable("KUNIO_T358_OUT");
        var log = new List<string>();
        int frames = int.TryParse(Environment.GetEnvironmentVariable("KUNIO_T358_FRAMES"), out int f) ? f : 200;
        string? error = null;
        string[]? pads = Environment.GetEnvironmentVariable("KUNIO_T358_PADS")?.Split(',');
        string[][] pokes = (Environment.GetEnvironmentVariable("KUNIO_T358_POKE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')).ToArray();
        int every = int.TryParse(Environment.GetEnvironmentVariable("KUNIO_T358_EVERY"), out int e0) ? e0 : 100;
        for (int i = 1; i <= frames && error == null; i++)
        {
            if (pads != null) { m.Pads[0] = PadsAt(pads, i, 0); m.Pads[1] = PadsAt(pads, i, 1); }
            foreach (string[] poke in pokes)                                    // KUNIO_T358_POKE: "frame:address:value" items (decimal : hex : hex)
                if (int.Parse(poke[0]) == i) m.Poke(Convert.ToInt32(poke[1], 16), Convert.ToByte(poke[2], 16));
            try { m.RunFrame(); }
            catch (Exception e) when (e is UnsupportedOpcodeException or DivideByZeroException or InvalidOperationException) { error = e.Message; }
            if (folder != null && Environment.GetEnvironmentVariable("KUNIO_T358_DUMP") is { } dump && int.TryParse(dump, out int d) && i % d == 0)
                File.WriteAllBytes(Path.Combine(folder, $"ram{i:D5}.bin"), m.Ram.ToArray().Concat(m.Wram.ToArray()).ToArray());
            if (folder != null && (i % every == 0 || error != null || i == 30))
            {
                SavePng(m.Frame, Path.Combine(folder, $"f{i:D4}.png"));
                log.Add($"{i} pc={m.Cpu.PC:X4} banks={m.PrgBank(0):X2},{m.PrgBank(1):X2},{m.PrgBank(2):X2} outer={m.Outer:X2} $58/59={m.Ram[0x58]:X2}/{m.Ram[0x59]:X2} colours={m.Frame.Distinct().Count()}");
            }
        }
        if (folder != null)
        {
            log.Add("error: " + error);
            if (error != null) log.AddRange(m.Trace());
            log.AddRange(m.WatchLog.Take(int.TryParse(Environment.GetEnvironmentVariable("KUNIO_T358_WATCHN"), out int wn) ? wn : 60));
            log.Add("unknown io: " + string.Join(" ", m.UnknownIo.Select(p => $"{p.Key}x{p.Value}")));
            log.Add("outer: " + string.Join(" ", m.OuterValues.Select(p => $"{p.Key:X2}x{p.Value}")));
            File.WriteAllLines(Path.Combine(folder, "log.txt"), log);
            if (m.ApuLog != null) File.WriteAllLines(Path.Combine(folder, "apu.txt"), m.ApuLog);
            // E15.b: the CHR offsets of the last frame's background cells (32 per row), to find the font's tiles.
            File.WriteAllLines(Path.Combine(folder, "tiles.txt"), Enumerable.Range(0, 30).Select(r => string.Join(" ", m.BackgroundChr.Skip(r * 32).Take(32).Select(o => o.ToString("X6")))));
        }
        Assert.Null(error);
        if (pads == null && frames == 200) Assert.Equal((1, 1), (m.Ram[0x58], m.Ram[0x59]));                          // the first logo screen (looked at: readable)
        Assert.True(m.Frame.Distinct().Count() >= 8, "blank screen");
    }

    // KUNIO_T358_PADS: "frame:mask[:port]" items (decimal : hex, port 0 or 1, bits 0-7 = A B Select Start Up Down Left Right), each held for 6 frames.
    private static byte PadsAt(string[] items, int frame, int port)
    {
        foreach (string item in items)
        {
            string[] part = item.Split(':');
            int start = int.Parse(part[0]);
            if ((part.Length > 2 ? int.Parse(part[2]) : 0) != port) continue;
            if (frame >= start && frame < start + 6) return Convert.ToByte(part[1], 16);
        }
        return 0;
    }

    private static void SavePng(byte[] indices, string path)
    {
        using FileStream file = File.Create(path);
        file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var raw = new byte[240 * 257];
        for (int y = 0; y < 240; y++) indices.AsSpan(y * 256, 256).CopyTo(raw.AsSpan(y * 257 + 1));
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true)) z.Write(raw);
        var palette = new byte[64 * 3];                                         // an approximate palette, for viewing only
        for (int i = 0; i < 64; i++)
        {
            int hue = i & 15, level = i >> 4;
            double y = hue is 14 or 15 ? 0 : hue == 13 ? 0.1 + 0.15 * level : hue == 0 ? 0.4 + 0.2 * level : 0.25 + 0.2 * level;
            double sat = hue is 0 or 13 or 14 or 15 ? 0 : 0.3 * (level == 3 ? 0.5 : 1), ang = (hue - 1) / 12.0 * 2 * Math.PI + 4.1;
            double u = sat * Math.Cos(ang), v = sat * Math.Sin(ang);
            palette[i * 3] = (byte)Math.Clamp(255 * (y + 1.14 * v), 0, 255);
            palette[i * 3 + 1] = (byte)Math.Clamp(255 * (y - 0.395 * u - 0.581 * v), 0, 255);
            palette[i * 3 + 2] = (byte)Math.Clamp(255 * (y + 2.03 * u), 0, 255);
        }
        Chunk(file, "IHDR", new byte[] { 0, 0, 1, 0, 0, 0, 0, 240, 8, 3, 0, 0, 0 });
        Chunk(file, "PLTE", palette);
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        byte[] body = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        uint crc = 0xFFFFFFFF;
        foreach (byte b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1; }
        s.Write(BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(data.Length)));
        s.Write(body);
        s.Write(BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder((int)~crc)));
    }
}
