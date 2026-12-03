using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E17.a: the humans' passes of the new modes by the length of the press (<see cref="HeldPasses"/>).</summary>
public sealed class HeldPassesTests
{
    private const int Ball = 12;
    private const byte Left = 0x02;
    private static readonly MatchConfig Config = new(1, 0, team0: 0, team1: 3);

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // The kickoff pass (A at step 120, the kickoff's own input) and back to pad 0's player in play: object 0 has the ball at step 190.
    // The other side's outfield players are then put $258 px to the right; running left while holding, pad 0's player keeps the ball for more than two seconds.
    private static byte[] InPlay(ClassicPrgRom rom, bool rules, bool clear = true)
    {
        var match = new ClassicMatch(rom, MatchStarter.Start(Config, rom, 0x2468).Ram) { Rules = rules ? new MatchRules(Config) : null };
        for (int s = 0; s < 190; s++) match.Step(new byte[] { (byte)(s >= 120 && s < 125 ? 0x80 : 0), 0, 0, 0 });
        Assert.Equal((0, 2, 0, 0), (match.Ram[0x58], match.Ram[0x59], match.Ram[0x568], match.Ram[0x4D6]));
        byte[] state = match.SaveState();
        if (!clear) return state;
        int away = (state[0x314] | state[0x327] << 8) + 0x258;
        for (int o = 1; o < 10; o += 2) { state[0x314 + o] = (byte)away; state[0x327 + o] = (byte)(away >> 8); }
        return state;
    }

    private sealed record Kick(int AtStep, int Lift, bool Flat, int Distance, int Y);

    // Holds A for <hold> steps (with <direction> held throughout), releases, and reports the pass: the step the ball's movement 4 began
    // (counted from the press), its first vertical speed, and how far the ball got in 90 steps.
    private static Kick Pass(ClassicPrgRom rom, byte[] state, MatchRules? rules, int hold, byte direction = 0, byte after = 0)
    {
        var match = new ClassicMatch(rom, state) { Rules = rules };
        int x0 = match.Ram[0x314 + Ball] | match.Ram[0x327 + Ball] << 8, y0 = match.Ram[0x34D + Ball] | match.Ram[0x360 + Ball] << 8;
        int at = -1, lift = 0;
        bool flat = false;
        for (int s = 0; s < hold + 120; s++)
        {
            match.Step(new byte[] { (byte)((s < hold ? 0x80 : 0) | (s < hold + 2 ? direction : after)), 0, 0, 0 });
            int movement = match.Ram[0x459 + Ball] & 0x7F;
            if (at < 0 && (movement == 4 || movement == 6 || movement == 7))   // a flat pass is $07 after its first step
            {
                at = s;
                lift = match.Ram[0x420 + Ball] | match.Ram[0x42E + Ball] << 8;
            }
            if (at == s) flat = movement == 7;
            if (at >= 0 && s == at + (after != 0 ? 20 : 90)) break;
        }

        int x = match.Ram[0x314 + Ball] | match.Ram[0x327 + Ball] << 8, y = match.Ram[0x34D + Ball] | match.Ram[0x360 + Ball] << 8;
        return new Kick(at, lift, flat, Math.Abs(x - x0) + Math.Abs(y - y0), y);
    }

    [SkippableFact]
    public void ThePassWaitsForTheRelease()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom, true);
        Kick original = Pass(rom, InPlay(rom, false), null, 40, Left);
        Kick held = Pass(rom, state, new MatchRules(Config), 40, Left);
        Assert.InRange(original.AtStep, 0, 39);                                 // the original kicks while the button is still down
        Assert.InRange(held.AtStep, 40, 70);                                    // the held pass only after the release at step 40
    }

    [SkippableFact]
    public void ThePressLengthSetsTheHeight()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom, true);
        Kick shortPass = Pass(rom, state, new MatchRules(Config), 10, Left);
        Kick medium = Pass(rom, state, new MatchRules(Config), 80, Left);
        Kick strong = Pass(rom, state, new MatchRules(Config), 125, Left);
        Assert.True(shortPass.AtStep >= 10 && medium.AtStep >= 80 && strong.AtStep >= 125, $"{shortPass} {medium} {strong}");
        Assert.True(shortPass.Flat && shortPass.Lift == 0, $"short: {shortPass}");
        Assert.True(!medium.Flat && medium.Lift > 0, $"medium: {medium}");
        Assert.True(!strong.Flat && strong.Lift > 0, $"strong: {strong}");
    }

    /// <summary>For one distance: the short pass is flat ($10, the fastest multiplier), the medium the distance's lofted profile (never
    /// below index 4), the strong <see cref="HeldPasses.HighSteps"/> steps slower, so its flight is longer and its arc higher.</summary>
    [SkippableFact]
    public void ProfilesByClass()
    {
        ClassicPrgRom rom = Rom();
        var ram = new byte[ClassicMatch.StateSize];
        int Factor(int pressClass, int distance)
        {
            ram[0x34] = (byte)distance; ram[0x36] = 0;
            HeldPasses.Profile(ram, rom, pressClass);
            return ram[0x2C] | ram[0x2D] << 8;
        }

        foreach (int distance in new[] { 1, 5, 9, 14 })
        {
            Assert.Equal(0xA00, Factor(0, distance));
            Assert.True(Factor(2, distance) < Factor(1, distance) || Factor(1, distance) == 0x100,
                $"distance {distance}: strong {Factor(2, distance):X} medium {Factor(1, distance):X}");
        }

        HeldPasses.Profile(ram, rom, 1);
        Assert.NotEqual(0x10, ram[0x2B]);
    }

    [SkippableFact]
    public void LosingTheBallDropsTheHeldPass()
    {
        ClassicPrgRom rom = Rom();
        var rules = new MatchRules(Config);
        var match = new ClassicMatch(rom, InPlay(rom, true, clear: false)) { Rules = rules };
        int longest = 0, s = 0;
        for (; s < 120 && match.Ram[0x4D6] == 0; s++)                          // standing with A down until the other side takes the ball
        {
            match.Step(new byte[] { 0x80, 0, 0, 0 });
            longest = Math.Max(longest, match.Passes.Holding(0, 0));
        }

        Assert.True(longest > 10 && match.Ram[0x4D6] != 0, $"held {longest}, owner {match.Ram[0x4D6]:X2} at step {s}");
        for (int k = 0; k < 30; k++)
        {
            match.Step(new byte[4]);                                            // the release passes nothing
            Assert.NotEqual(0x0A, match.Ram[0x479]);
            Assert.Equal(-1, match.Passes.Holding(0, 0));                       // dropped at the next step
        }

        Assert.Equal(0, HeldPasses.ClassOf(HeldPasses.Medium - 1));
        Assert.Equal(1, HeldPasses.ClassOf(HeldPasses.Medium));
        Assert.Equal(2, HeldPasses.ClassOf(HeldPasses.Strong));
    }

    /// <summary>After a human's pass the held direction bends it as 06:96DA bends a shot (Up: the ball's Y gets smaller).</summary>
    [SkippableFact]
    public void HeldDirectionCurlsThePass()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom, true);
        Kick straight = Pass(rom, state, new MatchRules(Config), 80, Left, 0);
        Kick up = Pass(rom, state, new MatchRules(Config), 80, Left, 0x08), down = Pass(rom, state, new MatchRules(Config), 80, Left, 0x04);
        Assert.True(up.Y < straight.Y && straight.Y < down.Y, $"up {up.Y:X}, straight {straight.Y:X}, down {down.Y:X}");
    }

    /// <summary>A press being held is part of the snapshot: a copy made in the middle of it kicks the same pass at the same step.</summary>
    [SkippableFact]
    public void AHeldPressSurvivesASnapshot()
    {
        ClassicPrgRom rom = Rom();
        var a = new ClassicMatch(rom, InPlay(rom, true)) { Rules = new MatchRules(Config) };
        for (int s = 0; s < 50; s++) a.Step(new byte[] { 0x80 | Left, 0, 0, 0 });
        Assert.True(a.Passes.Active);
        byte[] saved = a.SaveState();
        Assert.Equal(ClassicMatch.SnapshotSize, saved.Length);
        var b = new ClassicMatch(rom, saved) { Rules = new MatchRules(Config) };
        Assert.Equal(a.Hash(), b.Hash());
        for (int s = 0; s < 120; s++)
        {
            byte pad = (byte)(s < 30 ? 0x80 | Left : 0);
            a.Step(new byte[] { pad, 0, 0, 0 });
            b.Step(new byte[] { pad, 0, 0, 0 });
            Assert.Equal(a.Hash(), b.Hash());
        }

        var older = new ClassicMatch(rom, saved.AsSpan(0, ClassicMatch.StateSize + 3).ToArray()) { Rules = new MatchRules(Config) };
        Assert.False(older.Passes.Active);                                     // a snapshot from before E17.a holds nothing
        byte[] bad = (byte[])saved.Clone();
        bad[ClassicMatch.StateSize + 3] = 0x20;                                // no such object
        Assert.Throws<ArgumentException>(() => b.LoadState(bad));
    }
}
