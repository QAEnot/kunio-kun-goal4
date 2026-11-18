using System.Globalization;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// Renders the PPU dumps of research/mesen/ppu_dump.lua (private, research/traces/ppu/) and requires
/// the picture of Mesen. The dump holds the PPU state at the end of the previous frame and every
/// register access up to the end of the frame with its scanline and dot; the test replays them
/// through <see cref="PpuBus"/> and renders 240 lines. Mesen's screen is RGB through its palette, so
/// the colour indices are compared through one index→RGB map learned over all dumps: every pixel
/// must agree with it, and no index may map to two colours.
/// </summary>
public sealed class MesenFrameTests
{
    private readonly ITestOutputHelper _output;

    public MesenFrameTests(ITestOutputHelper output) => _output = output;

    private static string Folder => Path.Combine(LocalAssets.TracesDirectory, "ppu");

    public static IEnumerable<object[]> Dumps() =>
        Directory.Exists(Folder)
            ? Directory.EnumerateFiles(Folder, "*-f*.txt").OrderBy(p => p, StringComparer.Ordinal).Select(p => new object[] { Path.GetFileName(p) })
            : Array.Empty<object[]>();

    /// <summary>
    /// An access Mesen reports at dot d is applied before the renderer processes dot d + this
    /// offset (calibrated against the dumps, E4.2.d).
    /// </summary>
    internal static int DotOffset =
        int.TryParse(Environment.GetEnvironmentVariable("KUNIO_PPU_DOT_OFFSET"), out int o) ? o : 1;

    [SkippableFact]
    public void RenderedFramesEqualMesenScreens()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] files = Dumps().Select(d => (string)d[0]).ToArray();
        Skip.If(files.Length == 0, $"No PPU dumps in {Folder} (scripts/Invoke-PpuDump.ps1).");

        // Pass 1: render everything; Mesen's palette is the most frequent RGB of each index.
        var rendered = new List<(string File, PpuFrame Frame, int[] Screen)>();
        var votes = new Dictionary<int, int>[64];
        for (int i = 0; i < 64; i++) votes[i] = new Dictionary<int, int>();
        foreach (string file in files)
        {
            Dump dump = Dump.Load(Path.Combine(Folder, file));
            PpuFrame frame = Render(dump, LocalAssets.Rom!.Chr);
            rendered.Add((file, frame, dump.Screen));
            for (int i = 0; i < frame.Pixels.Length; i++)
            {
                Dictionary<int, int> v = votes[frame.Pixels[i]];
                v[dump.Screen[i]] = v.TryGetValue(dump.Screen[i], out int n) ? n + 1 : 1;
            }
        }

        int[] colours = votes.Select(v => v.Count == 0 ? -1 : v.OrderByDescending(kv => kv.Value).First().Key).ToArray();

        // Pass 2: every pixel must have its index's colour.
        var report = new List<string>();
        string? detail = Environment.GetEnvironmentVariable("KUNIO_PPU_DIFF");
        foreach ((string file, PpuFrame frame, int[] screen) in rendered)
        {
            int conflicts = 0, first = -1;
            for (int i = 0; i < frame.Pixels.Length; i++)
            {
                if (colours[frame.Pixels[i]] == screen[i]) continue;
                conflicts++;
                if (first < 0) first = i;
                if (detail == file && conflicts <= 40)
                    report.Add($"  ({i % 256},{i / 256}) ${frame.Pixels[i]:X2} Mesen {screen[i]:X6} bg={frame.BackgroundOpaque[i]}");
            }

            if (conflicts != 0)
                report.Add($"{file}: {conflicts} pixels differ, first at ({first % 256}, {first / 256}): index ${frame.Pixels[first]:X2} " +
                           $"Mesen {screen[first]:X6}, palette {colours[frame.Pixels[first]]:X6}");
        }

        int learned = colours.Count(c => c >= 0);
        _output.WriteLine($"{files.Length} frames, {learned} colour indices seen");
        Assert.True(report.Count == 0, string.Join(Environment.NewLine, report));
        Assert.True(learned >= 8, "A dumped frame should use more than a handful of colours.");
    }

    /// <summary>Applies the vblank accesses, then renders dot by dot with the in-frame accesses.</summary>
    internal static PpuFrame Render(Dump dump, byte[] chr)
    {
        var state = new PpuState(chr);
        dump.Restore(state);
        var bus = new PpuBus(state);
        var frame = new PpuFrame();
        int next = 0;
        int dmaWrites = 0;

        void Apply(Access a)
        {
            if (a.Read) { bus.Read(a.Address); return; }
            if (a.Address == 0x4014) { bus.OamDma(a.Page); dmaWrites = 0x100; return; }
            if (a.Address == 0x2004 && dmaWrites > 0) { dmaWrites--; return; }   // Mesen logs the DMA's own $2004 writes
            bus.Write(a.Address, a.Value);
        }

        List<Access> accesses = dump.Accesses;
        while (next < accesses.Count && accesses[next].Line >= 240) Apply(accesses[next++]);
        new ScanlineRenderer(state).RenderFrame(frame, (line, dot) =>
        {
            while (next < accesses.Count && accesses[next].Line == line && accesses[next].Dot + DotOffset <= dot) Apply(accesses[next++]);
            if (dot == 340)
                while (next < accesses.Count && accesses[next].Line == line) Apply(accesses[next++]);
        });
        return frame;
    }

    internal sealed record Access(int Line, int Dot, bool Read, int Address, byte Value, byte[] Page);

    internal sealed class Dump
    {
        public byte[] Vram = Array.Empty<byte>(), Palette = Array.Empty<byte>(), Oam = Array.Empty<byte>();
        public byte Control, Mask, BankSelect;
        public int V, T, FineX;
        public bool W;
        public byte[] Chr = new byte[6];
        public PpuMirroring Mirroring;
        public List<Access> Accesses = new();
        public int[] Screen = Array.Empty<int>();

        public void Restore(PpuState s)
        {
            Vram.CopyTo(s.Vram, 0);
            Palette.CopyTo(s.Palette, 0);
            Oam.CopyTo(s.Oam, 0);
            s.Control = Control; s.Mask = Mask; s.V = V; s.T = T; s.FineX = FineX; s.W = W;
            s.BankSelect = BankSelect; Chr.CopyTo(s.ChrBanks, 0); s.Mirroring = Mirroring;
        }

        public static Dump Load(string path)
        {
            var d = new Dump();
            foreach (string line in File.ReadLines(path))
            {
                string[] f = line.Split(' ');
                switch (f[0])
                {
                    case "vram": d.Vram = Convert.FromHexString(f[1]); break;
                    case "palette": d.Palette = Convert.FromHexString(f[1]); break;
                    case "oam": d.Oam = Convert.FromHexString(f[1]); break;
                    case "regs":
                        d.Control = Hex(f[1]); d.Mask = Hex(f[2]);
                        d.V = int.Parse(f[3], NumberStyles.HexNumber); d.T = int.Parse(f[4], NumberStyles.HexNumber);
                        d.FineX = int.Parse(f[5], NumberStyles.HexNumber); d.W = f[6] == "1"; d.BankSelect = Hex(f[7]);
                        for (int i = 0; i < 6; i++) d.Chr[i] = Hex(f[8 + i]);
                        d.Mirroring = f[14] == "1" ? PpuMirroring.Horizontal : PpuMirroring.Vertical;
                        break;
                    case "w":
                    case "r":
                        int address = int.Parse(f[3], NumberStyles.HexNumber);
                        d.Accesses.Add(new Access(int.Parse(f[1], CultureInfo.InvariantCulture), int.Parse(f[2], CultureInfo.InvariantCulture),
                            f[0] == "r", address, f[0] == "w" ? Hex(f[4]) : (byte)0,
                            f.Length > 5 ? Convert.FromHexString(f[5]) : Array.Empty<byte>()));
                        break;
                    case "screen":
                        string s = f[1];
                        d.Screen = new int[s.Length / 6];
                        for (int i = 0; i < d.Screen.Length; i++) d.Screen[i] = int.Parse(s.AsSpan(i * 6, 6), NumberStyles.HexNumber);
                        break;
                }
            }

            if (d.Screen.Length != PpuFrame.Width * PpuFrame.Height) throw new InvalidDataException($"{path}: incomplete dump.");
            return d;
        }

        private static byte Hex(string s) => byte.Parse(s, NumberStyles.HexNumber);
    }
}
