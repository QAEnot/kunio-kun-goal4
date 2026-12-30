using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E17.c: the T358 hack's passes in the new modes (<see cref="T358Passes"/>, research/notes/T358-PASSES.md).</summary>
public sealed class T358PassesTests
{
    private const int Ball = 12;
    private const byte A = 0x80, Up = 0x08, Down = 0x04, Left = 0x02, Right = 0x01;
    // E32.g: Original skills, so the pass timing is the ROM's (Hack's 4-frame A/B window holds a lone A 2 steps longer: BallShotAssistTests).
    private static readonly MatchConfig Config = new(1, 0, team0: 0, team1: 3, skillRule: SkillRule.Original);

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // The kickoff pass (A at step 120, the kickoff's own input) and back to pad 0's player in play: object 0 has the ball at step 190.
    // The other side's outfield players are then put $258 px to the right, so nobody takes the ball.
    private static byte[] InPlay(ClassicPrgRom rom, bool rules)
    {
        var match = new ClassicMatch(rom, MatchStarter.Start(Config, rom, 0x2468).Ram) { Rules = rules ? new MatchRules(Config) : null };
        for (int s = 0; s < 190; s++) match.Step(new byte[] { (byte)(s >= 120 && s < 125 ? 0x80 : 0), 0, 0, 0 });
        Assert.Equal((0, 2, 0, 0), (match.Ram[0x58], match.Ram[0x59], match.Ram[0x568], match.Ram[0x4D6]));
        byte[] state = match.SaveState();
        int away = (state[0x314] | state[0x327] << 8) + 0x258;
        for (int o = 1; o < 10; o += 2) { state[0x314 + o] = (byte)away; state[0x327 + o] = (byte)(away >> 8); }
        return state;
    }

    private sealed record Kick(int AtStep, int Movement, byte Float, int Dx, int Dy, ClassicMatch Match);

    // Pad 0: A for <hold> steps, <aim> for the first 8 steps, then <after> from step 16; the ball's first movement after possession, the
    // step it began, and how far it got <flight> steps later.
    private static Kick Pass(ClassicPrgRom rom, byte[] state, bool rules, int hold, byte aim, byte after = 0, int flight = 24)
    {
        var match = new ClassicMatch(rom, state) { Rules = rules ? new MatchRules(Config) : null };
        int x0 = 0, y0 = 0, at = -1, movement = 0;
        byte held = 0;
        for (int s = 0; s < 120; s++)
        {
            match.Step(new byte[] { (byte)((s < hold ? A : 0) | (s < 8 ? aim : s >= 16 ? after : 0)), 0, 0, 0 });
            int m = match.Ram[0x459 + Ball] & 0x7F;
            if (at < 0 && m != 3)
            {
                at = s;
                movement = match.Ram[0x459 + Ball];
                held = match.Passes.Float;
                x0 = match.Ram[0x314 + Ball] | match.Ram[0x327 + Ball] << 8;
                y0 = match.Ram[0x34D + Ball] | match.Ram[0x360 + Ball] << 8;
            }
            if (at >= 0 && s == at + flight) break;
        }

        Assert.True(at >= 0, "no pass");
        int x = match.Ram[0x314 + Ball] | match.Ram[0x327 + Ball] << 8, y = match.Ram[0x34D + Ball] | match.Ram[0x360 + Ball] << 8;
        return new Kick(at, movement, held, x - x0, y - y0, match);
    }

    /// <summary>The pass leaves on the press as in the original, whatever the press length.</summary>
    [SkippableFact]
    public void ThePassIsKickedOnThePress()
    {
        ClassicPrgRom rom = Rom();
        Kick original = Pass(rom, InPlay(rom, false), false, 3, Left);
        Kick tap = Pass(rom, InPlay(rom, true), true, 3, Left);
        Kick hold = Pass(rom, InPlay(rom, true), true, 40, Left);
        Assert.InRange(original.AtStep, 5, 30);
        Assert.Equal(original.AtStep, tap.AtStep);
        Assert.Equal(original.AtStep, hold.AtStep);
    }

    /// <summary>16:9D92: a near teammate gets a ground pass by 9E85, a far one a lofted pass by 9E45, none the original's table; set
    /// pieces the original's, flat only near and on the ground.</summary>
    [SkippableFact]
    public void ProfileByTheTeammate()
    {
        ClassicPrgRom rom = Rom();
        var ram = new byte[ClassicMatch.StateSize];
        (int Profile, int Factor) Run(int distance, int target, bool setPiece = false, byte height = 0)
        {
            var passes = new T358Passes();
            if (setPiece)
            {
                ram[0x5C] = 0x04;
                passes.Tick(ram);
                ram[0x5C] = 0;
            }
            passes.Searched(target);
            ram[0x38] = (byte)(distance << 4); ram[0x39] = (byte)(distance >> 4);
            ram[0x3A] = ram[0x3B] = 0;
            ram[0x386 + Ball] = height;
            passes.Profile(ram, Ball, rom);
            return (ram[0x2B], ram[0x2C] | ram[0x2D] << 8);
        }

        int Original(int index) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xA4C6 + index))) | rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xA4C7 + index))) << 8;
        Assert.Equal((0x10, 0x700), Run(1, 2));                                    // Z 0: ground, the fastest of 9E85's start
        Assert.Equal((0x10, 0xD00), Run(6, 2));                                    // Z 6
        Assert.Equal((0x06, 0x400), Run(6, 2, height: 3));                         // in the air: lofted by 9E45
        Assert.Equal((0x08, 0x500), Run(8, 2));                                    // Z 8: lofted
        Assert.Equal((0x0E, 0x700), Run(0x20, 2));                                 // Z $12, the profile at most $0E
        Assert.Equal((0x02, Original(2)), Run(2, 0xFF));                           // no teammate: the original's, never flat
        Assert.Equal((0x10, Original(0x10)), Run(2, 2, setPiece: true));           // set piece: the original's flat
        Assert.Equal((0x08, Original(8)), Run(8, 2, setPiece: true));
    }

    /// <summary>A held until the kick with a direction: the pass becomes a shot (movement $85, `$078F` = $10) in the held direction;
    /// a tap passes.</summary>
    [SkippableFact]
    public void AHeldPassBecomesAShot()
    {
        ClassicPrgRom rom = Rom();
        Kick tap = Pass(rom, InPlay(rom, true), true, 3, Up | Right, Up | Right);
        Kick shot = Pass(rom, InPlay(rom, true), true, 40, Up | Right, Up | Right);
        Kick original = Pass(rom, InPlay(rom, false), false, 40, Up | Right, Up | Right);
        Assert.NotEqual(0x85, tap.Movement & 0xFF);
        Assert.Equal(0, tap.Float);
        Assert.NotEqual(0x85, original.Movement & 0xFF);
        Assert.Equal(0x85, shot.Movement);
        Assert.Equal(0x10, shot.Float);
        Assert.True(shot.Dx > 0 && shot.Dy < 0, $"shot ({shot.Dx}, {shot.Dy})");
    }

    /// <summary>The shot goes the way held at the kick (the passer's angle follows the held direction, so 89E0's Left is taken).</summary>
    [SkippableFact]
    public void TheShotGoesTheHeldWay()
    {
        ClassicPrgRom rom = Rom();
        Kick left = Pass(rom, InPlay(rom, true), true, 40, Left, Left);
        Kick down = Pass(rom, InPlay(rom, true), true, 40, Down, Down);
        Assert.Equal((0x85, 0x85), (left.Movement, down.Movement));
        Assert.True(left.Dx < 0 && Math.Abs(left.Dy) < 8, $"left ({left.Dx}, {left.Dy})");
        Assert.True(down.Dy > 0 && Math.Abs(down.Dx) < 8, $"down ({down.Dx}, {down.Dy})");
    }

    /// <summary>No curl on an ordinary pass: holding Up or Down after it changes nothing.</summary>
    [SkippableFact]
    public void PassesDoNotCurl()
    {
        ClassicPrgRom rom = Rom();
        Kick straight = Pass(rom, InPlay(rom, true), true, 3, Left, 0, 30);
        Kick up = Pass(rom, InPlay(rom, true), true, 3, Left, Up, 30);
        Kick down = Pass(rom, InPlay(rom, true), true, 3, Left, Down, 30);
        Assert.Equal((straight.Dx, straight.Dy), (up.Dx, up.Dy));
        Assert.Equal((straight.Dx, straight.Dy), (down.Dx, down.Dy));
    }

    /// <summary>16:8400: an upward shot (`$0794` bit 7) is bent sideways by Right or Left, not by Up or Down.</summary>
    [SkippableFact]
    public void TheShotCurls()
    {
        ClassicPrgRom rom = Rom();
        int Flight(byte after)
        {
            var match = new ClassicMatch(rom, InPlay(rom, true)) { Rules = new MatchRules(Config) };
            int at = -1;
            for (int s = 0; s < 80; s++)
            {
                match.Step(new byte[] { (byte)(A | (at >= 0 ? after : Up)), 0, 0, 0 });
                if (at < 0 && match.Ram[0x459 + Ball] == 0x85)
                {
                    at = s;
                    Assert.True(match.Passes.Spin >= 0x80, $"spin {match.Passes.Spin:X2}");
                }

                if (at >= 0 && s == at + 20) return match.Ram[0x314 + Ball] | match.Ram[0x327 + Ball] << 8;
            }

            throw new Xunit.Sdk.XunitException("no shot");
        }

        int up = Flight(Up), right = Flight(Right), left = Flight(Left), down = Flight(Down);
        Assert.True(left < up && up < right, $"left {left:X4}, up {up:X4}, right {right:X4}");
        Assert.Equal(up, down);
    }

    /// <summary>The pass state is part of the snapshot: a copy made while the held-pass shot flies goes on the same way.</summary>
    [SkippableFact]
    public void TheShotSurvivesASnapshot()
    {
        ClassicPrgRom rom = Rom();
        var a = new ClassicMatch(rom, InPlay(rom, true)) { Rules = new MatchRules(Config) };
        int s = 0;
        for (; s < 60 && a.Passes.Float == 0; s++) a.Step(new byte[] { A | Up, 0, 0, 0 });
        Assert.True(a.Passes.Float != 0 && a.Passes.Active);
        byte[] saved = a.SaveState();
        Assert.Equal(ClassicMatch.SnapshotSize, saved.Length);
        var b = new ClassicMatch(rom, saved) { Rules = new MatchRules(Config) };
        Assert.Equal(a.Hash(), b.Hash());
        for (int k = 0; k < 60; k++)
        {
            byte pad = (byte)(k < 10 ? A | Down : 0);
            a.Step(new byte[] { pad, 0, 0, 0 });
            b.Step(new byte[] { pad, 0, 0, 0 });
            Assert.Equal(a.Hash(), b.Hash());
        }

        var older = new ClassicMatch(rom, saved.AsSpan(0, ClassicMatch.StateSize + 3).ToArray()) { Rules = new MatchRules(Config) };
        Assert.False(older.Passes.Active);
        byte[] bad = (byte[])saved.Clone();
        bad[ClassicMatch.StateSize + 3] = 0x20;                                // no such press counter
        Assert.Throws<ArgumentException>(() => b.LoadState(bad));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(255)]
    public void GuardAndCpuFlagUseTheRawPasserOffset(byte owner)
    {
        var ram = new byte[ClassicMatch.StateSize];
        var passes = new T358Passes();
        ram[0x4D6] = owner;
        ram[0x650 + owner] = 0x7F;
        Assert.True(passes.Human(ram, owner));
        ram[0x650 + owner] |= 0x80;
        Assert.False(passes.Human(ram, owner));
        ram[0x650 + owner] &= 0x7F;
        ram[0x5C] = 0x44;
        passes.Tick(ram);
        Assert.False(passes.Human(ram, owner));
        Assert.True(passes.Human(ram, (owner & 1) ^ 1));
    }

    [Fact]
    public void HeldShotUsesTheFirstAssignedPadAndWritesOnlyThePresetFields()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var passes = new T358Passes();
        ram[0x4D6] = ram[0x569] = ram[0x56B] = 6;
        ram[0x465] = 0x84;
        ram[0x05] = A | Up | Right;
        ram[0x07] = A | Down;
        ram[0x09] = A;
        passes.Tick(ram);
        Assert.Equal(0, passes.Presses(1)); // A fresh press suppresses this tick.
        ram[0x09] = 0;
        passes.Tick(ram);
        Assert.Equal(1, passes.Presses(1));
        var expected = (byte[])ram.Clone();
        expected[0x3F6 + Ball] = 0x04;
        expected[0x3E8 + Ball] = 0x89;
        expected[0x412 + Ball] = 0xFB;
        expected[0x404 + Ball] = 0xF7;
        expected[0x42E + Ball] = 0x06;
        expected[0x420 + Ball] = 0x80;
        expected[0x43C + Ball] = 0x80;
        expected[0x459 + Ball] = 0x85;
        passes.AfterSetup(ram);
        Assert.Equal(expected, ram);
        Assert.Equal(0x0F, passes.Spin);
        ram[0x399 + Ball] = 1;
        Assert.False(passes.KeepsShot(ram)); // Only the low height byte is tested.
    }

    [Fact]
    public void LeadChangesOnlyHighVelocityBytesAndWrapsAtBothEnds()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var passes = new T358Passes();
        passes.Searched(7);
        ram[0x3F6 + 7] = 0x70;
        ram[0x412 + 7] = 0x80;
        ram[0x3F6 + Ball] = 0xFF;
        ram[0x3E8 + Ball] = 0x46;
        ram[0x412 + Ball] = 0x01;
        ram[0x404 + Ball] = 0xCC;
        var expected = (byte[])ram.Clone();
        expected[0x3F6 + Ball] = 1;
        expected[0x412 + Ball] = 0xFF;
        passes.AfterSetup(ram);
        Assert.Equal(expected, ram);
    }
}
