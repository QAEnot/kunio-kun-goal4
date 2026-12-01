using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E13.d: halves, overtime and the end of a match with <see cref="MatchRules"/>.</summary>
public sealed class OvertimeTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static ClassicMatch Start(ClassicPrgRom rom, MatchConfig config) =>
        new(rom, MatchStarter.Start(config, rom, 0x1357).Ram) { Rules = new MatchRules(config) };

    private static void Poke(ClassicMatch match, params (int Address, int Value)[] bytes)
    {
        byte[] state = match.SaveState();
        foreach (var (a, v) in bytes) state[a] = (byte)v;
        match.LoadState(state);
    }

    private sealed record Log(List<string> Screens, List<string> Halves, int Breaks);

    /// <summary>Plays to the end (or to the penalties) with A pressed now and then; the score is forced to
    /// <paramref name="score"/>(half) while a half runs.</summary>
    private Log Play(ClassicMatch match, Func<int, (int, int)> score)
    {
        var log = new Log(new(), new(), 0);
        int breaks = 0, previous = -1, lastHalf = -1;
        for (int s = 0; s < 40000 && !match.Over && (match.Ram[0x57] & 0x20) == 0; s++)
        {
            byte press = (byte)(s % 40 == 0 ? 0x80 : 0);
            match.Step(new byte[] { press, press, 0, 0 });
            byte[] r = match.Ram.ToArray();
            if (match.HalfBreak) breaks++;
            if (r[0x58] == 0 && r[0x59] == 1 && r[0x559] != lastHalf)
            {
                lastHalf = r[0x559];
                log.Halves.Add($"{r[0x559]} {r[0x5C1]}:{r[0x5C0]}{r[0x5BF]} {r[0x52A] & 1}{r[0x52B] & 1}");
            }

            if (r[0x58] == 0 && r[0x59] == 2)
            {
                var (a, b) = score(r[0x559]);
                if (r[0x52E] != a || r[0x52F] != b) Poke(match, (0x52E, a), (0x52F, b));
            }

            int screen = r[0x58] << 8 | r[0x59];
            if (screen != previous && screen is not (0x000 or 0x001 or 0x002 or 0x004 or 0x005 or 0x006)) log.Screens.Add($"{screen:X3}");
            previous = screen;
        }

        output.WriteLine(string.Join(" ", log.Screens.Aggregate(new List<string>(), (l, x) => { if (l.Count == 0 || l[^1] != x) l.Add(x); return l; })) + " | " + string.Join(", ", log.Halves));
        return log with { Breaks = breaks };
    }

    [SkippableFact]
    public void AWinEndsAfterTwoHalvesOfTheSetLength()
    {
        ClassicMatch match = Start(Rom(), new MatchConfig(halfSeconds: 190));
        Log log = Play(match, _ => (2, 1));
        Assert.True(match.Over);
        Assert.Equal(new[] { "0 3:10 01", "1 3:10 10" }, log.Halves);
        Assert.Equal(1, log.Breaks);
        Assert.Contains("009", log.Screens);
        Assert.DoesNotContain("00B", log.Screens);
        ulong hash = match.Hash();
        match.Step(new byte[] { 0xFF, 0, 0, 0 });
        Assert.Equal(hash, match.Hash());
    }

    [SkippableFact]
    public void ALevelScoreGoesToTwoOvertimeHalvesAndPenalties()
    {
        ClassicMatch match = Start(Rom(), new MatchConfig(overtimeSeconds: 45));
        Log log = Play(match, _ => (1, 1));
        Assert.Equal(new[] { "0 2:00 01", "1 2:00 10", "2 0:45 01", "3 0:45 10" }, log.Halves);      // the kickoff alternates as in T358
        Assert.Equal(3, log.Breaks);
        Assert.Contains("00C", log.Screens);
        Assert.Equal(0x20, match.Ram[0x57] & 0x20);
    }

    [SkippableTheory]
    [InlineData(2)]
    [InlineData(3)]
    public void AGoalInOvertimeDoesNotEndIt(int half)
    {
        ClassicMatch match = Start(Rom(), new MatchConfig());
        Log log = Play(match, h => h >= half ? (1, 2) : (1, 1));
        Assert.True(match.Over);
        Assert.Equal(4, log.Halves.Count);
        Assert.Contains("009", log.Screens);
        Assert.Equal(0, match.Ram[0x57] & 0x20);
    }

    [SkippableFact]
    public void WithoutOvertimeALevelScoreGoesToThePenaltiesOrEndsAsADraw()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start(rom, new MatchConfig(overtime: false));
        Log log = Play(match, _ => (0, 0));
        Assert.Equal(2, log.Halves.Count);
        Assert.Equal(0x20, match.Ram[0x57] & 0x20);

        foreach (bool overtime in new[] { false, true })
        {
            match = Start(rom, new MatchConfig(overtime: overtime, penalties: false));
            log = Play(match, _ => (3, 3));
            Assert.True(match.Over);
            Assert.Equal(overtime ? 4 : 2, log.Halves.Count);
            Assert.DoesNotContain("009", log.Screens);
            Assert.Equal(0, match.Ram[0x57] & 0x20);
            Assert.Equal("00C", log.Screens[^2]);
        }
    }

    [SkippableFact]
    public void ABreakSurvivesASnapshot()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch a = Start(rom, new MatchConfig());
        for (int s = 0; !a.HalfBreak; s++)
        {
            Assert.True(s < 20000);
            byte press = (byte)(s % 40 == 0 ? 0x80 : 0);
            a.Step(new byte[] { press, press, 0, 0 });
        }

        var b = new ClassicMatch(rom, a.SaveState()) { Rules = a.Rules };
        Assert.True(b.HalfBreak);
        Assert.Equal(a.Hash(), b.Hash());
        Assert.Equal((0, 0), (a.Ram[0x58], a.Ram[0x59]));
        for (int s = 0; s < 800; s++)
        {
            byte press = (byte)(s % 40 == 0 ? 0x80 : 0);
            a.Step(new byte[] { press, press, 0, 0 });
            b.Step(new byte[] { press, press, 0, 0 });
            Assert.False(a.HalfBreak);
            Assert.Equal(a.Hash(), b.Hash());
        }
    }

    /// <summary>The break without the original's menu leads into the same second half as the menu with "continue" chosen by both sides: with
    /// the RNG state, what the exit draws from it, the frame counter and the blinking cursor taken over, 1500 steps are equal.</summary>
    [SkippableFact]
    public void TheBreakEqualsTheOriginalMenusExit()
    {
        ClassicPrgRom rom = Rom();
        var random = new Random(0xE13D);
        for (int n = 0; n < 6; n++)
        {
            var config = new MatchConfig(rain: n % 5, wind: n % 3, humidity: 20 * n, surface: (FieldSurface)(n % 3), team0: n, team1: n + 1);
            var rules = new ClassicMatch(rom, MatchStarter.Start(config, rom, (ushort)(0x1111 + n)).Ram) { Rules = new MatchRules(config) };
            byte[] before = Array.Empty<byte>();
            for (int s = 0; !rules.HalfBreak; s++)
            {
                Assert.True(s < 20000);
                before = rules.Ram.ToArray();
                byte press = (byte)(s % 40 == 0 ? 0x80 : 0);
                rules.Step(new byte[] { press, press, 0, 0 });
            }

            var menu = new ClassicMatch(rom, before);
            for (int s = 0; !(menu.Ram[0x58] == 0 && menu.Ram[0x59] == 0); s++)
            {
                Assert.True(s < 3000, $"{menu.Ram[0x58]:X2}/{menu.Ram[0x59]:X2}");
                byte press = (byte)(s % 10 == 9 ? 0x80 : 0);
                menu.Step(new byte[] { press, press, 0, 0 });
            }

            byte[] m = menu.Ram.ToArray(), o = rules.Ram.ToArray();
            foreach (int a in new[] { 0x45, 0x46, 0x300, 0x5F1, 0x5E5, 0x5F2, 0x5F3, 0x5F4, 0x5FB, 0xD9, 0x52A, 0x52B }) o[a] = m[a];
            Array.Copy(m, 0x5D5, o, 0x5D5, 12);
            var x = new ClassicMatch(rom, m);
            var y = new ClassicMatch(rom, o);
            var pads = new byte[4];
            for (int s = 0; s < 1500; s++)
            {
                if (s % 7 == 0) for (int p = 0; p < 4; p++) pads[p] = (byte)(random.Next(256) & 0xCF);
                x.Step(pads);
                y.Step(pads);
                foreach (var (from, to) in MatchStarterTests.Compared)
                    for (int a = from; a < to; a++)
                        if (x.Ram[a] != y.Ram[a])
                            Assert.Fail($"case {n} step {s}: ${a:X4} menu {x.Ram[a]:X2} ours {y.Ram[a]:X2}; start diff " +
                                string.Join(" ", Enumerable.Range(0, 0x800).Where(k => !MainLoopOracle.IsInterruptDomain(k) && k is not (>= 0x100 and < 0x200) && m[k] != o[k]).Select(k => $"{k:X3}:{m[k]:X2}/{o[k]:X2}")));
            }
        }
    }
}
