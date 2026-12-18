using System;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E32.g: the input assist of <see cref="SkillRule.Hack"/> for the shot from the ball (developer, 2026-12-18): A and B up to
/// <see cref="T358Skills.PairWindow"/> frames apart are A+B, and a follow-up A or B that comes while the lifted ball is still high waits
/// for it (E32.h: as long as the lift lasts). Original keeps the ROM's 2-frame window and no buffer. Frame numbers of the
/// measurement: tasks/E32-t358-skills/g-ball-shot-window/NOTES.md.</summary>
public sealed class BallShotAssistTests
{
    private const int Ball = 12;
    private const byte A = 0x80, B = 0x40, Up = 0x08;

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static MatchConfig Config(SkillRule rule) => new(1, 0, team0: 0, team1: 3, skillRule: rule);

    // T358PassesTests.InPlay: pad 0's object 0 holds the ball standing at step 190, the other side's outfield players far away.
    private static byte[] InPlay(ClassicPrgRom rom)
    {
        var match = new ClassicMatch(rom, MatchStarter.Start(Config(SkillRule.Hack), rom, 0x2468).Ram) { Rules = new MatchRules(Config(SkillRule.Hack)) };
        for (int s = 0; s < 190; s++) match.Step(new byte[] { (byte)(s >= 120 && s < 125 ? 0x80 : 0), 0, 0, 0 });
        Assert.Equal((0, 0), (match.Ram[0x568], match.Ram[0x4D6]));
        byte[] state = match.SaveState();
        int away = (state[0x314] | state[0x327] << 8) + 0x258;
        for (int o = 1; o < 10; o += 2) { state[0x314 + o] = (byte)away; state[0x327 + o] = (byte)(away >> 8); }
        return state;
    }

    private static ClassicMatch Match(ClassicPrgRom rom, byte[] state, SkillRule rule) => new(rom, state) { Rules = new MatchRules(Config(rule)) };

    // The first step at which object 0's movement or the ball's movement (low 7 bits) is <value>; -1 when none within <frames> steps.
    private static int First(ClassicMatch match, Func<int, byte> pad, int obj, int value, int frames = 45, Action<int, ClassicMatch>? each = null)
    {
        int at = -1;
        for (int s = 0; s < frames; s++)
        {
            match.Step(new byte[] { pad(s), 0, 0, 0 });
            each?.Invoke(s, match);
            if (at < 0 && (match.Ram[0x459 + obj] & 0x7F) == value) at = s;
        }
        return at;
    }

    /// <summary>A, then B 3 frames later: the ROM's window (07:FBA9 = 2) lets the lone A through at frame 2 (pass $0A); Hack waits 4
    /// frames and makes it A+B (the lift $0E at frame 3). B 5 frames later is a lone A in both.</summary>
    [SkippableFact]
    public void AAndBThreeFramesApartAreAPlusBInHackOnly()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom);
        Func<int, byte> late3 = s => (byte)((s < 8 ? A : 0) | (s >= 3 && s < 8 ? B : 0));
        Assert.Equal(2, First(Match(rom, state, SkillRule.Original), late3, 0, 0x0A, 20));
        Assert.Equal(-1, First(Match(rom, state, SkillRule.Original), late3, 0, 0x0E, 20));
        Assert.Equal(3, First(Match(rom, state, SkillRule.Hack), late3, 0, 0x0E, 20));
        Assert.Equal(-1, First(Match(rom, state, SkillRule.Hack), late3, 0, 0x0A, 20));
        Func<int, byte> late3Up = s => (byte)((s < 8 ? A | Up : 0) | (s >= 3 && s < 8 ? B : 0));
        Assert.Equal(3, First(Match(rom, state, SkillRule.Hack), late3Up, 0, 0x30, 20));        // the jump with the ball
        Func<int, byte> late5 = s => (byte)((s < 8 ? A : 0) | (s >= 5 && s < 8 ? B : 0));
        Assert.Equal(4, First(Match(rom, state, SkillRule.Hack), late5, 0, 0x30, 20));          // a held lone A: 4 frames, not 2
        // (E32.i: a lone A of a holder on the ground is the jump with the ball $30 and its pass $39 in Hack, no ground pass $0A)
    }

    // A+B for 2 frames (the lift: ball movement $0A, falling back to the ground at step 34), then <button> tapped 3 frames at <k>.
    private static Func<int, byte> Lift(byte button, int k) => s => (byte)(s < 2 ? A | B : s >= k && s < k + 3 ? button : 0);

    /// <summary>B tapped at step 20 comes before the ball is in reach: the original kicks the air ($07 at 22, the ball lands at 34); Hack
    /// holds it and kicks at step 30, the ball is shot (ball movement 5). The waiting press is part of the snapshot.</summary>
    [SkippableFact]
    public void AnEarlyFollowUpWaitsForTheBall()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom);
        Assert.Equal(-1, First(Match(rom, state, SkillRule.Original), Lift(B, 20), Ball, 0x05));
        Assert.Equal(22, First(Match(rom, state, SkillRule.Original), Lift(B, 20), 0, 0x07));

        byte[]? mid = null;
        var hack = Match(rom, state, SkillRule.Hack);
        int shot = First(hack, Lift(B, 20), Ball, 0x05, 45, (s, m) => { if (s == 25) mid = m.SaveState(); });
        Assert.Equal(32, shot);
        Assert.NotNull(mid);
        Assert.NotEqual(0, mid![ClassicMatch.SnapshotSize - 4] & 0x20);                         // pad 0: B waiting
        Assert.Equal(30, First(Match(rom, state, SkillRule.Hack), Lift(B, 20), 0, 0x07));

        var copy = Match(rom, mid, SkillRule.Hack);
        Assert.Equal(32 - 26, First(copy, s => Lift(B, 20)(s + 26), Ball, 0x05, 19));

        Assert.True(First(Match(rom, state, SkillRule.Hack), Lift(A, 20), 0, 0x0D) == 30);  // A (pass $0D) waits the same way
    }

    /// <summary>E32.h: the buffer lasts the whole lift (E32.g: 8 frames, B at 12 was lost): B at 12 kicks at 30 in Hack (the original kicks
    /// the air at 14); B at 28 still shoots in both.</summary>
    [SkippableFact]
    public void EarlyPressesWaitTheWholeLiftAndLatePressesStillShoot()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom);
        Assert.Equal(30, First(Match(rom, state, SkillRule.Hack), Lift(B, 12), 0, 0x07, 33));
        Assert.Equal(32, First(Match(rom, state, SkillRule.Hack), Lift(B, 12), Ball, 0x05));
        Assert.Equal(-1, First(Match(rom, state, SkillRule.Original), Lift(B, 12), Ball, 0x05));
        foreach (SkillRule rule in new[] { SkillRule.Original, SkillRule.Hack })
            Assert.InRange(First(Match(rom, state, rule), Lift(B, 28), Ball, 0x05), 31, 34);
    }

    /// <summary>The jump with the ball (A+B with up): B in the air is read from the raw press (04:B5CF), so any new B press from the
    /// second step of the jump to its landing gives $37 in both modes; B still held from the A+B gives nothing.</summary>
    [SkippableFact]
    public void TheJumpFollowUpIsUnchanged()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom);
        foreach (SkillRule rule in new[] { SkillRule.Original, SkillRule.Hack })
        {
            Assert.Equal(3, First(Match(rom, state, rule), s => (byte)((s < 2 ? A | B | Up : 0) | (s >= 3 && s < 6 ? B : 0)), 0, 0x37, 20));
            Assert.Equal(15, First(Match(rom, state, rule), s => (byte)((s < 2 ? A | B | Up : 0) | (s >= 15 && s < 18 ? B : 0)), 0, 0x37, 20));
            Assert.Equal(-1, First(Match(rom, state, rule), s => (byte)(s < 2 ? A | B | Up : s < 20 ? B : 0), 0, 0x37, 20));
        }
    }

    /// <summary>The cost of the wider window: a lone A held 4 steps or more reaches the router 2 steps later (a 3-step tap 1 step, on its
    /// release; 1-2 steps none), so the pass (A with left) leaves up to 2 steps later. The T358 held-pass shot (16:8937, ball movement
    /// $85) still needs A held 6 steps.</summary>
    [SkippableFact]
    public void ALoneHeldAIsTwoStepsLater()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = InPlay(rom);
        (int At, int Ball) Pass(SkillRule rule, int hold)
        {
            var m = Match(rom, state, rule);
            for (int s = 0; s < 30; s++)
            {
                m.Step(new byte[] { (byte)((s < hold ? A : 0) | (s < 12 ? 0x02 : 0)), 0, 0, 0 });
                if ((m.Ram[0x459 + Ball] & 0x7F) != 3) return (s, m.Ram[0x459 + Ball]);
            }
            return (-1, 0);
        }

        int[] holds = { 1, 2, 3, 4, 5, 6, 8 };
        Assert.Equal(new[] { (5, 0x07), (6, 0x07), (6, 0x07), (6, 0x07), (6, 0x07), (6, 0x85), (6, 0x85) },
            Array.ConvertAll(holds, h => Pass(SkillRule.Original, h)));
        // E32.i: in Hack the lone A is the jump with the ball, then its pass (ball 4) or, A held with the direction, the pass-shot $85.
        var hack = Array.ConvertAll(holds, h => Pass(SkillRule.Hack, h));
        Assert.All(hack, r => Assert.True(r.At > 0 && (r.Ball & 0x7F) is 4 or 5, $"{r}"));
        Assert.Equal(0x85, hack[^1].Ball);
    }
}
