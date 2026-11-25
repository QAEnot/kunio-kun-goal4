using System.Globalization;
using System.Text.Json;
using Kunio.Game.Core;
using Kunio.Game.Core.Tests;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// E4.8: the client's "Play" (power-on, title, menus, match) runs on the content pack's sparse ROM
/// (<c>data/rom-ranges.json</c>, E8) exactly as on the full ROM, presentation included (its ports read PRG tables
/// that Core does not, e.g. 05:89E1 and 05:8A67). Lockstep from <see cref="ClassicPresentation.PowerOn"/>: a route of
/// research/mesen/start_scenarios.lua, then 1500 match steps with seeded pads (12000 for "default": a whole match with half time, match end and the tally 02/0E; KUNIO_PACK_STEPS=30000 runs four league matches); and the title with neutral pads through
/// the attract demo. After every step the RAM and every frame's pixels must be equal; a byte missing from the pack
/// throws.
/// </summary>
public class PackStartTests(ITestOutputHelper output)
{
    private static List<(int Kind, int Start, byte[] Bytes)> PackRanges(NesRomImage image)
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "data", "rom-ranges.json");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
        var ranges = new List<(int, int, byte[])>();
        foreach (JsonElement r in json.RootElement.GetProperty("ranges").EnumerateArray())
        {
            bool prg = r.GetProperty("kind").GetString() == "prg";
            int start = int.Parse(r.GetProperty("start").GetString()!.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            int length = r.GetProperty("length").GetInt32();
            byte[] source = prg ? image.Prg : image.Chr;
            ranges.Add((prg ? ClassicPrgRom.RangePrg : ClassicPrgRom.RangeChr, start, source.AsSpan(start, length).ToArray()));
        }
        // The pack carries the whole CHR ROM (rom/chr.bin).
        ranges.Add((ClassicPrgRom.RangeChr, 0, image.Chr.ToArray()));
        return ranges;
    }

    [SkippableTheory]
    [InlineData("default", 12000)]                                              // a whole match (KUNIO_PACK_STEPS for more)
    [InlineData("other-teams", 1500)]
    [InlineData("two-humans", 1500)]
    [InlineData("rain", 1500)]
    [InlineData("", 0)]                                                         // neutral pads: title, attract demo, title
    public void PlayRunsOnThePack(string scenario, int matchLimit)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        if (scenario == "default" && int.TryParse(Environment.GetEnvironmentVariable("KUNIO_PACK_STEPS"), out int more)) matchLimit = more;
        var full = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        ClassicPrgRom sparse = ClassicPrgRom.FromRanges(PackRanges(LocalAssets.Rom!));
        byte[] a = new byte[ClassicMatch.StateSize], b = new byte[ClassicMatch.StateSize];
        var pa = new ClassicPresentation(LocalAssets.Rom!.Chr);
        var pb = new ClassicPresentation(LocalAssets.Rom!.Chr);
        var fa = new List<byte[]>();
        var fb = new List<byte[]>();
        pa.PowerOn(a, full, f => fa.Add((byte[])f.Pixels.Clone()));
        pb.PowerOn(b, sparse, f => fb.Add((byte[])f.Pixels.Clone()));
        StartRoutes? route = scenario.Length == 0 ? null : StartRoutes.For(scenario);
        uint seed = 4242;
        byte[] pads = new byte[4];
        int matchSteps = 0, step = 0, resultsAt = -1;
        string last = "";
        var path = new List<string>();
        var screens = new SortedSet<string>();
        int limit = scenario.Length == 0 ? 3500 : 40000;
        for (; step < limit && (route == null || (matchSteps < matchLimit && (resultsAt < 0 || matchSteps < resultsAt + 600))); step++)
        {
            screens.Add($"{a[0x58]:X2}/{a[0x59] & 0x7F:X2}");
            if (route != null && !route.Done) { (byte p1, byte p2) = route.Next(a); pads[0] = p1; pads[1] = p2; }
            else if (route != null)
            {
                matchSteps++;
                if (step % 6 == 0) { seed = unchecked(seed * 1103515245 + 12345); pads[0] = (byte)(seed >> 16 & (a[0x58] == 2 ? 0xFF : 0xCF)); seed = unchecked(seed * 1103515245 + 12345); pads[1] = (byte)(seed >> 16 & 0xCF); }
                if (matchSteps is 300 or 420) pads[0] = 0x10;                   // Start: pause, then resume (07:CB5F)
                if (a[0x58] == 3 && resultsAt < 0) resultsAt = matchSteps;
                string now = $"{a[0x58]:X2}/{a[0x59] & 0x7F:X2}";
                if (now != last) { if (now is "00/0A" or "00/0B" or "00/0C" or "02/0E" or "02/09" or "02/0D") path.Add($"{now}@{matchSteps}"); last = now; }
            }
            fa.Clear(); fb.Clear();
            string where = $"{scenario} step {step} screen {a[0x58]:X2}/{a[0x59]:X2}";
            try { pa.Step(a, full, pads, f => fa.Add((byte[])f.Pixels.Clone())); }
            catch (NotSupportedException e) { Assert.Fail($"{where}: Core frontier on the full ROM: {e.Message}"); }
            try { pb.Step(b, sparse, pads, f => fb.Add((byte[])f.Pixels.Clone())); }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException or NotSupportedException)
            { Assert.Fail($"{where}: on the pack ROM: {e.Message}"); }
            Assert.True(a.AsSpan().SequenceEqual(b), $"{where}: RAM differs");
            Assert.Equal(fa.Count, fb.Count);
            for (int i = 0; i < fa.Count; i++) Assert.True(fa[i].AsSpan().SequenceEqual(fb[i]), $"{where}: frame {i} differs");
        }
        output.WriteLine($"{(scenario.Length == 0 ? "neutral" : scenario)}: {step} steps ({matchSteps} in the match, results at {resultsAt}), {pa.Frames} frames, screens {string.Join(' ', screens)}; after the route: {string.Join(' ', path.Take(40))}; score {a[0x52E]:X2}-{a[0x52F]:X2}");
    }
}
