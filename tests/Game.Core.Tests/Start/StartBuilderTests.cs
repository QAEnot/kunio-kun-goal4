using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>E3.3.f: <see cref="ClassicMatch.NewMatch"/> beyond the four captures (<see cref="StartCaptureTests"/>).</summary>
public class StartBuilderTests(ITestOutputHelper output)
{
    private static readonly int[] SelectTeams = { 0, 11, 9, 14, 13, 7 };                 // 05:8CFE
    private static readonly int[] MenuTwoTeams = { 1, 7, 14, 10, 3, 5, 13, 11, 2, 6, 15, 9 }; // 05:89F9 low nibbles

    [SkippableFact]
    public void UnsupportedOptionsAreRejected()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var env = new ClassicMatchEnvironment(0, 0, 0, 1, 0, 0, 0, 0);
        var cases = new (string, ClassicMatchOptions)[]
        {
            ("seed without $25 bits", new ClassicMatchOptions(0, 1, 0x81, 1, 0x0000)),
            ("family $10", new ClassicMatchOptions(0, 1, 0x11, 1, 0x2525)),
            ("family $80 mode $82", new ClassicMatchOptions(0, 1, 0x82, 1, 0x2525)),
            ("family $80 team 0 = 3", new ClassicMatchOptions(3, 1, 0x81, 1, 0x2525)),
            ("family $80 with environment", new ClassicMatchOptions(0, 1, 0x81, 1, 0x2525, env)),
            ("family $80 team 1 = 0 (not in 05:89F9)", new ClassicMatchOptions(0, 0, 0x81, 1, 0x2525)),
            ("family $40 team 1 = 1 (not in 05:8CFE)", new ClassicMatchOptions(0, 1, 0x41, 1, 0x2525)),
            ("difficulty 3", new ClassicMatchOptions(0, 11, 0x43, 2, 0x2525)),
            ("family $40 one player", new ClassicMatchOptions(0, 11, 0x41, 1, 0x2525)),
            ("family $20 three players", new ClassicMatchOptions(0, 11, 0x21, 3, 0x2525)),
        };
        foreach (var (name, o) in cases)
        {
            var e = Assert.Throws<NotSupportedException>(() => ClassicMatch.NewMatch(prg, o));
            output.WriteLine($"{name}: {e.Message}");
        }
    }

    /// <summary>Every family-$80 opponent and a grid of family $40/$20 options (teams, players, difficulty, random
    /// environments): NewMatch either returns a state with exactly those options (checked in the builder and here)
    /// from which 300 match steps run, or rejects them with <see cref="NotSupportedException"/> (counted).</summary>
    [SkippableFact]
    public void OptionsAreAppliedAndTheMatchRuns()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var random = new Random(0xE33F);
        var options = new List<ClassicMatchOptions>();
        foreach (int t in MenuTwoTeams) options.Add(new ClassicMatchOptions(0, t, 0x81, 1, (ushort)(random.Next(0x10000) | 0x2525)));
        for (int i = 0; i < 40; i++)
        {
            byte family = random.Next(2) == 0 ? (byte)0x40 : (byte)0x20;
            ClassicMatchEnvironment? env = random.Next(2) == 0 ? null : new ClassicMatchEnvironment(random.Next(4), random.Next(3),
                new[] { 0, 0x10, 0x40, 0x50 }[random.Next(4)], random.Next(5), random.Next(5), random.Next(3), random.Next(4), random.Next(4));
            int humans = family == 0x40 ? random.Next(2, 5) : random.Next(1, 3);   // 05:865B/8698 side choices
            options.Add(new ClassicMatchOptions(SelectTeams[random.Next(6)], SelectTeams[random.Next(6)], (byte)(family | random.Next(3)),
                humans, (ushort)(random.Next(0x10000) | 0x2525), env));
        }
        int built = 0, rejected = 0;
        var reasons = new SortedDictionary<string, int>();
        foreach (var o in options)
        {
            ClassicMatch match;
            try { match = ClassicMatch.NewMatch(prg, o); }
            catch (NotSupportedException e) { rejected++; reasons[e.Message] = reasons.GetValueOrDefault(e.Message) + 1; output.WriteLine($"rejected: teams {o.Team0}/{o.Team1} mode ${o.Mode:X2} players {o.HumanCount} env {(o.Environment is null ? "-" : "set")}"); continue; }
            var ram = match.Ram;
            Assert.Equal(0, ram[0x58]); Assert.Equal(0, ram[0x59]);
            Assert.Equal(o.Team0, ram[0x52C] & 0x0F); Assert.Equal(o.Team1, ram[0x52D] & 0x0F);
            Assert.Equal(o.Mode, ram[0x57] & 0xF7); Assert.Equal(o.HumanCount, ram[0x5D]);
            for (int s = 0; s < 300; s++) match.Step(new byte[4]);
            built++;
        }
        output.WriteLine($"{options.Count} option sets: {built} built and played 300 steps, {rejected} rejected: " +
            string.Join("; ", reasons.Select(r => $"{r.Value}× {r.Key}")));
        Assert.Equal(options.Count, built);
    }
}
