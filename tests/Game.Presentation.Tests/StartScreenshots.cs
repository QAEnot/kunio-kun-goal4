using System.IO.Compression;
using Kunio.Game.Core;
using Kunio.Game.Core.Tests;
using Kunio.Game.Presentation;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// Screenshots of the native start path (E3): power-on with zero RAM, a route of research/mesen/start_scenarios.lua
/// through the ported title and menus, then the match, rendered by <see cref="ClassicPresentation"/> with the content
/// pack's palette. Runs only with KUNIO_SCREENSHOTS=&lt;folder&gt; (the images contain ROM graphics: keep them private).
/// Per screen ($58/$59): a PNG 90 frames after it starts and one shortly before it changes; plus match frames.
/// </summary>
public class StartScreenshots(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData("default")]
    [InlineData("two-humans")]
    [InlineData("rain")]
    public void Capture(string scenario)
    {
        string? folder = Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
        Skip.If(folder is null, "Set KUNIO_SCREENSHOTS to a folder to write the screenshots.");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string palettePath = Path.Combine(LocalAssets.RepositoryRoot, "artifacts", "packs", "classic", "palette", "nes.pal");
        Skip.IfNot(File.Exists(palettePath), "No content pack palette.");
        byte[] palette = File.ReadAllBytes(palettePath);
        Directory.CreateDirectory(folder!);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var presentation = new ClassicPresentation(LocalAssets.Rom!.Chr);
        byte[] ram = new byte[ClassicMatch.StateSize];
        ClassicPowerOn.Run(ram, rom);
        var route = StartRoutes.For(scenario);
        byte[] last = new byte[PpuFrame.Width * PpuFrame.Height];
        string screen = "";
        int index = 0, matchSteps = 0;
        var history = new Queue<byte[]>();
        int sinceChange = 0;
        for (int step = 0; step < 20000 && matchSteps < 1500; step++)
        {
            string now = $"{ram[0x58]:X2}-{ram[0x59] & 0x7F:X2}";
            if (now != screen)
            {
                if (history.Count > 0 && screen.Length > 0) Save(history.Peek(), palette, Path.Combine(folder!, $"{scenario}-{index++:D2}-screen-{screen}.png"));
                screen = now; history.Clear(); sinceChange = 0;
            }
            (byte p1, byte p2) = route.Next(ram);
            presentation.Step(ram, rom, new byte[] { p1, p2, 0, 0 }, f =>
            {
                Buffer.BlockCopy(f.Pixels, 0, last, 0, last.Length);
                history.Enqueue((byte[])last.Clone());
                while (history.Count > 8) history.Dequeue();
                if (++sinceChange == 90) Save(last, palette, Path.Combine(folder!, $"{scenario}-{index++:D2}-screen-{screen}-mid.png"));
            });
            if (ram[0x58] == 0 && step > 0 && route.Done) matchSteps++;
            if (matchSteps is 200 or 700 or 1400) Save(last, palette, Path.Combine(folder!, $"{scenario}-{index++:D2}-match-{matchSteps}.png"));
        }
        output.WriteLine($"{scenario}: {index} screenshots in {folder}.");
    }

    /// <summary>Neutral pads from power-on: the title (idle) and the attract demo match.</summary>
    [SkippableFact]
    public void TitleAndDemo()
    {
        string? folder = Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
        Skip.If(folder is null, "Set KUNIO_SCREENSHOTS to a folder to write the screenshots.");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string palettePath = Path.Combine(LocalAssets.RepositoryRoot, "artifacts", "packs", "classic", "palette", "nes.pal");
        Skip.IfNot(File.Exists(palettePath), "No content pack palette.");
        byte[] palette = File.ReadAllBytes(palettePath);
        Directory.CreateDirectory(folder!);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var presentation = new ClassicPresentation(LocalAssets.Rom!.Chr);
        byte[] ram = new byte[ClassicMatch.StateSize];
        ClassicPowerOn.Run(ram, rom);
        long frame = 0, demoStart = -1;
        var shots = new SortedSet<long> { 400, 900, 1400 };
        for (int step = 0; step < 3000; step++)
        {
            if (demoStart < 0 && ram[0x58] == 0 && ram[0x58B] >= 0x80) { demoStart = frame; shots.Add(frame + 400); shots.Add(frame + 1200); shots.Add(frame + 2000); }
            presentation.Step(ram, rom, new byte[4], f =>
            {
                frame++;
                if (shots.Contains(frame)) Save(f.Pixels, palette, Path.Combine(folder!, $"title-{frame:D5}-screen-{ram[0x58]:X2}-{ram[0x59] & 0x7F:X2}.png"));
            });
        }
        output.WriteLine($"title and demo: {frame} frames, demo from frame {demoStart}.");
    }

    private static void Save(byte[] indices, byte[] palette, string path) => SavePng(indices, PpuFrame.Width, PpuFrame.Height, palette, path);

    internal static void SavePng(byte[] indices, int w, int h, byte[] palette, string path, ReadOnlySpan<byte> extra = default)
    {
        using var raw = new MemoryStream();
        for (int y = 0; y < h; y++)
        {
            raw.WriteByte(0);
            for (int x = 0; x < w; x++)
            {
                int index = indices[y * w + x];
                if (index >= 64 && !extra.IsEmpty) raw.Write(extra.Slice((index - 64) * 3, 3));
                else raw.Write(palette.AsSpan((index & 0x3F) * 3, 3));
            }
        }
        using var file = File.Create(path);
        file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        WriteBe(ihdr, 0, w); WriteBe(ihdr, 4, h); ihdr[8] = 8; ihdr[9] = 2;
        Chunk(file, "IHDR", ihdr);
        using var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) raw.WriteTo(zs);
        Chunk(file, "IDAT", z.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; WriteBe(len, 0, data.Length); s.Write(len);
        byte[] body = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type).CopyTo(body, 0);
        data.CopyTo(body, 4);
        s.Write(body);
        var c = new byte[4]; WriteBe(c, 0, (int)Crc32(body)); s.Write(c);
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }

    private static void WriteBe(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }
}
