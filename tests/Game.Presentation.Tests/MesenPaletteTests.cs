using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// E4.4.e: the exported Mesen palette (scripts/Export-MesenPalette.ps1, private artifacts/palette/mesen.pal or
/// <c>KUNIO_PALETTE</c>) turns every rendered Mesen PPU dump into exactly Mesen's screen, pixel by pixel.
/// </summary>
public sealed class MesenPaletteTests(ITestOutputHelper output)
{
    private static string PalettePath => Environment.GetEnvironmentVariable("KUNIO_PALETTE")
        ?? Path.Combine(LocalAssets.RepositoryRoot, "artifacts", "palette", "mesen.pal");

    [SkippableFact]
    public void PaletteReproducesMesenScreens()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.If(!File.Exists(PalettePath), $"No exported palette at {PalettePath} (scripts/Export-MesenPalette.ps1).");
        byte[] palette = File.ReadAllBytes(PalettePath);
        Assert.Equal(192, palette.Length);
        string folder = Path.Combine(LocalAssets.TracesDirectory, "ppu");
        string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*-f*.txt").OrderBy(p => p, StringComparer.Ordinal).ToArray() : Array.Empty<string>();
        Skip.If(files.Length == 0, "No PPU dumps.");
        var used = new HashSet<int>();
        long pixels = 0;
        foreach (string file in files)
        {
            MesenFrameTests.Dump dump = MesenFrameTests.Dump.Load(file);
            PpuFrame frame = MesenFrameTests.Render(dump, LocalAssets.Rom!.Chr);
            for (int i = 0; i < frame.Pixels.Length; i++)
            {
                int c = frame.Pixels[i] & 0x3F;
                int rgb = palette[3 * c] << 16 | palette[3 * c + 1] << 8 | palette[3 * c + 2];
                Assert.True(rgb == dump.Screen[i], $"{Path.GetFileName(file)} ({i % 256},{i / 256}): index ${c:X2} palette {rgb:X6} Mesen {dump.Screen[i]:X6}");
                used.Add(c);
            }
            pixels += frame.Pixels.Length;
        }
        output.WriteLine($"{files.Length} dumps, {pixels} pixels equal Mesen's screen; {used.Count} distinct colour indices checked.");
    }
}
