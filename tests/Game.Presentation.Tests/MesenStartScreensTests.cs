using System.Globalization;
using Kunio.Game.Core;
using Kunio.Game.Core.Tests;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// The native start path against Mesen's screen, sprites included: research/traces/start/&lt;scenario&gt;-screens.screens.txt
/// (scripts/Invoke-StartCapture.ps1 -Screens n: Mesen's picture at the end of every n-th frame, from power-on with the
/// route of research/mesen/start_scenarios.lua) and the same route through <see cref="ClassicPresentation"/> from
/// power-on, coloured with the exported Mesen palette (artifacts/palette/mesen.pal, private; looked up in the main
/// checkout from a worktree). Native frame k (counted from the first logic step) is Mesen frame "loop" + k + offset.
/// Core runs no lag frames, so the offset may change along the route: each Mesen frame must equal, pixel for pixel, one
/// native frame within <see cref="Window"/> of the offset of the previous match (the first is searched in 0..Window),
/// Reported: the offsets used, and how often <c>$58/$59</c> differ at the time each side reads them (Mesen at the end of
/// the frame, in the middle of a logic step; native in the NMI after the step's main code), which is not a picture
/// difference.
/// </summary>
public class MesenStartScreensTests(ITestOutputHelper output)
{
    private const int Window = 8;

    private static string PathFor(string scenario) => Path.Combine(LocalAssets.TracesDirectory, "start", scenario + "-screens.screens.txt");

    private static string? PalettePath()
    {
        foreach (string root in new[] { LocalAssets.RepositoryRoot, Path.GetFullPath(Path.Combine(LocalAssets.RepositoryRoot, "..", "..")) })
        {
            string p = Path.Combine(root, "artifacts", "palette", "mesen.pal");
            if (File.Exists(p)) return p;
        }
        return null;
    }

    [SkippableTheory]
    [InlineData("default")]
    [InlineData("two-humans")]
    [InlineData("rain")]
    public void StartScreensEqualMesen(string scenario)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string path = PathFor(scenario);
        Skip.IfNot(File.Exists(path), $"No Mesen screens: scripts/Invoke-StartCapture.ps1 -Scenario {scenario} -Suffix -screens -Screens 8.");
        string? palettePath = PalettePath();
        Skip.If(palettePath is null, "No exported Mesen palette (scripts/Export-MesenPalette.ps1).");
        byte[] pal = File.ReadAllBytes(palettePath!);
        int[] colour = Enumerable.Range(0, 64).Select(i => pal[i * 3] << 16 | pal[i * 3 + 1] << 8 | pal[i * 3 + 2]).ToArray();
        (int loop, List<(int Frame, byte Screen, byte Sub, int[] Rgb)> dumps) = Load(path);

        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] ram = new byte[ClassicMatch.StateSize];
        var presentation = new ClassicPresentation(LocalAssets.Rom!.Chr);
        presentation.PowerOn(ram, prg, null);                                   // its NMIs take the first palette
        var route = StartRoutes.For(scenario);
        var frames = new List<(byte[] Pixels, byte Screen, byte Sub)> { (Array.Empty<byte>(), 0, 0) };   // native frame k at index k
        int last = dumps.Max(d => d.Frame) - loop + 2 * Window + 2;
        for (int step = 0; frames.Count <= last && step < 20000; step++)
        {
            (byte p1, byte p2) = route.Next(ram);
            presentation.Step(ram, prg, new byte[] { p1, p2, 0, 0 }, f => frames.Add(((byte[])f.Pixels.Clone(), ram[0x58], ram[0x59])));
        }

        var report = new List<string>();
        var offsets = new List<string>();
        int offset = 0, matched = 0, previous = int.MinValue, screenLag = 0;
        bool first = true;
        foreach (var d in dumps)
        {
            int k0 = d.Frame - loop;
            if (k0 < 1) continue;                                               // before the first logic step
            int bestOffset = 0, bestConflicts = int.MaxValue, bestAt = -1;
            for (int o = first ? 0 : offset - Window; o <= offset + Window; o++)
            {
                int k = k0 - o;
                if (k < 1 || k >= frames.Count) continue;
                (int conflicts, int at) = Diff(frames[k].Pixels, d.Rgb, colour);
                if (conflicts < bestConflicts || (conflicts == bestConflicts && Math.Abs(o - offset) < Math.Abs(bestOffset - offset)))
                { bestOffset = o; bestConflicts = conflicts; bestAt = at; }
            }
            if (bestConflicts != 0)
            {
                report.Add($"Mesen frame {d.Frame} (screen {d.Screen:X2}/{d.Sub:X2}): no native frame within offset {offset}±{Window} matches; " +
                    $"best {bestOffset} with {bestConflicts} pixels, first at ({bestAt % 256}, {bestAt / 256})");
                continue;
            }
            var n = frames[k0 - bestOffset];
            if (n.Screen != d.Screen || (n.Sub & 0x7F) != (d.Sub & 0x7F)) screenLag++;
            offset = bestOffset; first = false; matched++;
            if (offset != previous) { offsets.Add($"{offset} from frame {d.Frame} ({d.Screen:X2}/{d.Sub & 0x7F:X2})"); previous = offset; }
        }
        output.WriteLine($"{scenario}: {matched} of {dumps.Count(d => d.Frame > loop)} Mesen frames equal; loop at {loop}; offsets: {string.Join(", ", offsets)}; " +
            $"{screenLag} with another $58/$59 at the time read (Mesen: end of the frame, mid-step; native: the NMI after the step)");
        Assert.True(report.Count == 0, string.Join(Environment.NewLine, report.Take(20)));
    }

    private static (int Conflicts, int First) Diff(byte[] pixels, int[] rgb, int[] colour)
    {
        int conflicts = 0, first = -1;
        for (int i = 0; i < pixels.Length; i++)
            if (colour[pixels[i] & 0x3F] != rgb[i]) { conflicts++; if (first < 0) first = i; }
        return (conflicts, first);
    }

    private static (int, List<(int, byte, byte, int[])>) Load(string path)
    {
        int loop = -1;
        var dumps = new List<(int, byte, byte, int[])>();
        foreach (string line in File.ReadLines(path))
        {
            string[] f = line.Split(' ');
            if (f[0] == "loop") loop = int.Parse(f[1], CultureInfo.InvariantCulture);
            else if (f[0] == "screen")
            {
                string hex = f[4];
                var rgb = new int[PpuFrame.Width * PpuFrame.Height];
                if (hex.Length != rgb.Length * 6) throw new InvalidDataException($"{path}: frame {f[1]} is incomplete.");
                for (int i = 0; i < rgb.Length; i++) rgb[i] = int.Parse(hex.AsSpan(i * 6, 6), NumberStyles.HexNumber);
                dumps.Add((int.Parse(f[1], CultureInfo.InvariantCulture), byte.Parse(f[2], NumberStyles.HexNumber), byte.Parse(f[3], NumberStyles.HexNumber), rgb));
            }
        }
        if (loop < 0) throw new InvalidDataException($"{path}: no loop line.");
        return (loop, dumps);
    }
}
