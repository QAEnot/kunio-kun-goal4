using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Content.Tests;

/// <summary>E8.c: the classic pack built from the ROM loads (E7.b) and plays the same matches as the full ROM.</summary>
public sealed class PackBuilderTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kunio-classic-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [SkippableFact]
    public void BuiltPackPlaysLikeTheFullRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string romPath = LocalAssets.RomPath;
        ClassicRomImage image = ClassicRomImage.Load(romPath);
        string inventory = File.ReadAllText(Path.Combine(LocalAssets.RepositoryRoot, "data", "rom-ranges.json"));
        IReadOnlyList<PackFileEntry> files = ClassicPackBuilder.Build(image, inventory, _dir);
        ResolvedContent pack = ContentPack.LoadSet(_dir);
        Assert.True(pack.Rom.IsSparse);
        Assert.Equal("classic@1.0.0", pack.PackList);
        Assert.Empty(pack.Warnings);
        int prgBytes = ClassicPackBuilder.ReadPrgRanges(inventory).Sum(r => r.Length);
        Assert.Equal(prgBytes, files.Single(f => f.Kind == "prg-ranges").Size);
        // E8.e: the DMC samples are in the pack, byte-equal to the ROM, and outside the sparse ROM Core reads.
        Assert.Equal(385, files.Single(f => f.Kind == "dmc-samples").Size);
        for (int o = 0x1FE40; o < 0x1FE40 + 385; o++)
            Assert.True(pack.TryReadSample(o, out byte v) && v == image.Prg.ReadByte(ClassicRomAddress.Physical(15, (ushort)(0xE000 | (o & 0x1FFF)))), $"DMC byte 0x{o:X5}");

        string capture = LocalAssets.TraceFiles().Where(p => Path.GetFileName(p).StartsWith("a5-", StringComparison.Ordinal) && File.Exists(CaptureStart.PathFor(p)))
            .OrderBy(p => p, StringComparer.Ordinal).FirstOrDefault() ?? "";
        Skip.If(capture.Length == 0, "No private A5 captures with start snapshots.");
        byte[] start = CaptureStart.Load(CaptureStart.PathFor(capture)).Ram;
        foreach (uint seed in new uint[] { 1000, 1001, 1002 })
        {
            var full = new ClassicMatch(image.Prg, start);
            var sparse = new ClassicMatch(pack.Rom, start);
            uint s = seed;
            var pads = new byte[4];
            // Same generator as HeadlessMatchRunTests.SeededPads: a direction and A/B for pads 1 and 2 every 6 steps (no
            // Start/Select, whose pause path is not ported yet).
            byte[] directions = { 0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05 }, buttons = { 0x00, 0x80, 0x40, 0xC0 };
            string end = "6000 steps";
            for (int step = 0; step < 6000; step++)
            {
                if (step % 6 == 0)
                    for (int port = 0; port < 2; port++)
                    {
                        s = unchecked(s * 1103515245 + 12345);
                        int r = (int)(s >> 16);
                        pads[port] = (byte)(directions[r % 9] | buttons[(r / 9) % 4]);
                    }
                try { full.Step(pads); }
                catch (NotSupportedException e) { end = e.Message; Assert.Equal(e.Message, Assert.Throws<NotSupportedException>(() => sparse.Step(pads)).Message); break; }
                sparse.Step(pads);
                if (step % 100 == 99) Assert.True(full.Hash() == sparse.Hash(), $"seed {seed}: hash differs after step {step + 1}");
            }
            Assert.Equal(full.Hash(), sparse.Hash());
            Assert.True(full.Steps >= 5000, $"seed {seed}: only {full.Steps} steps ({end})");
            output.WriteLine($"seed {seed}: {full.Steps} steps, hash {full.Hash():X16} on full ROM and pack; {end}");
        }
        output.WriteLine($"pack: {string.Join(", ", files.Select(f => $"{f.Path} {f.Size} B"))}; gameplay hash {pack.GameplayHash}");
    }

    /// <summary>The optional system palette lands in palette/nes.pal, loads back, joins the presentation hash and
    /// leaves the gameplay hash unchanged; a wrong size is refused.</summary>
    [SkippableFact]
    public void PaletteIsAddedAsDisplayData()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        string inventory = File.ReadAllText(Path.Combine(LocalAssets.RepositoryRoot, "data", "rom-ranges.json"));
        byte[] palette = Enumerable.Range(0, 192).Select(i => (byte)(i * 7)).ToArray();   // test bytes, not a real palette
        ClassicPackBuilder.Build(image, inventory, _dir, palette);
        ResolvedContent with = ContentPack.LoadSet(_dir);
        Assert.Equal(palette, with.SystemPalette);
        Directory.Delete(_dir, true);
        ClassicPackBuilder.Build(image, inventory, _dir);
        ResolvedContent without = ContentPack.LoadSet(_dir);
        Assert.Null(without.SystemPalette);
        Assert.Equal(without.GameplayHash, with.GameplayHash);
        Assert.NotEqual(without.PresentationHash, with.PresentationHash);
        Directory.Delete(_dir, true);
        Assert.Throws<FormatException>(() => ClassicPackBuilder.Build(image, inventory, _dir, new byte[191]));
    }

    [SkippableFact]
    public void BuilderRefusesANonEmptyFolder()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "x.txt"), "x");
        Assert.Throws<IOException>(() => ClassicPackBuilder.Build(ClassicRomImage.Load(LocalAssets.RomPath), "{\"ranges\":[]}", _dir));
    }

    [Fact]
    public void RangesAreMerged()
    {
        const string json = "{\"ranges\":[{\"kind\":\"prg\",\"start\":\"0x00010\",\"length\":4},{\"kind\":\"chr\",\"start\":\"0x00000\",\"length\":9}," +
                            "{\"kind\":\"prg\",\"start\":\"0x00000\",\"length\":16},{\"kind\":\"prg\",\"start\":\"0x00012\",\"length\":4},{\"kind\":\"prg\",\"start\":\"0x00020\",\"length\":1}]}";
        Assert.Equal(new[] { (0x00, 0x16), (0x20, 1) }, ClassicPackBuilder.ReadPrgRanges(json));
    }
}
