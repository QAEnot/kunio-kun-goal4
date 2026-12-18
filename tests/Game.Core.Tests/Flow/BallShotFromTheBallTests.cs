using System;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E32.h: the shot from the ball (developer, 2026-12-18: "the ball must rise, then a kick / pass / pass-shot with the foot; with
/// forward, with the head"). Every chain here was run step for step on the T358 machine (tests/Nes.Oracle.Tests/T358SkillProbe.cs,
/// scenarios "step-*"; tasks/E32-t358-skills/h-ball-shot-fix/NOTES.md): Core gives the same actions in both skill modes. The only
/// difference is the input assist of <see cref="SkillRule.Hack"/>: a follow-up pressed at once after the lift waits for the falling ball.</summary>
public sealed class BallShotFromTheBallTests
{
    private const int Ball = 12;
    private const byte A = 0x80, B = 0x40, Up = 0x08, Right = 0x01;

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static MatchConfig Config(SkillRule rule) => new(1, 0, team0: 0, team1: 3, skillRule: rule);

    private static int X(byte[] r, int o) => r[0x314 + o] | r[0x327 + o] << 8;

    // Pad 0's object 0 holds the ball standing (as BallShotAssistTests), the other side's outfield players far away.
    private static byte[] Holding(ClassicPrgRom rom)
    {
        var match = new ClassicMatch(rom, MatchStarter.Start(Config(SkillRule.Hack), rom, 0x2468).Ram) { Rules = new MatchRules(Config(SkillRule.Hack)) };
        for (int s = 0; s < 190; s++) match.Step(new byte[] { (byte)(s >= 120 && s < 125 ? A : 0), 0, 0, 0 });
        Assert.Equal((0, 0, 0x80), (match.Ram[0x568], match.Ram[0x4D6], match.Ram[0x52A]));
        byte[] state = match.SaveState();
        int away = X(state, 0) + 0x258;
        for (int o = 1; o < 10; o += 2) { state[0x314 + o] = (byte)away; state[0x327 + o] = (byte)(away >> 8); }
        return state;
    }

    // Object 0 standing on a loose ball at rest: it shoots (B), the ball comes to rest loose, object 0 is put 4 pixels behind it
    // (the probe's "ride" placement).
    private static byte[] Loose(ClassicPrgRom rom)
    {
        var m = new ClassicMatch(rom, Holding(rom)) { Rules = new MatchRules(Config(SkillRule.Original)) };   // E32.i: Hack would jump on B
        for (int s = 0; s < 400; s++)
        {
            m.Step(new byte[] { (byte)(s < 3 ? B : 0), 0, 0, 0 });
            byte[] r = m.Ram.ToArray();
            if (s <= 20 || ((r[0x52A] | r[0x52B]) & 0x80) != 0 || r[0x392] != 0 || (r[0x459] & 0x7F) != 1) continue;
            if ((r[0x465] & 0x7F) is not (0x03 or 0x07 or 0x09)) continue;
            byte[] state = m.SaveState();
            int bx = X(state, Ball) - 4;
            state[0x314] = (byte)bx; state[0x327] = (byte)(bx >> 8);
            state[0x34D] = state[0x34D + Ball]; state[0x360] = state[0x360 + Ball];
            return state;
        }
        throw new InvalidOperationException("No loose ball at rest.");
    }

    private static ClassicMatch Match(ClassicPrgRom rom, byte[] state, SkillRule rule) => new(rom, state) { Rules = new MatchRules(Config(rule)) };

    // A+B (with <abDir>) at steps 0-1, then <button> (with <dir>) at steps <at>..<at+hold-1>.
    private static Func<int, byte> Script(byte abDir, byte button, byte dir, int at, int hold = 2) =>
        s => (byte)((s < 2 ? A | B | abDir : 0) | (s >= at && s < at + hold ? button | dir : 0));

    // The first step at which object <obj>'s movement (low 7 bits) is <value>; -1 when none within <frames> steps.
    private static int First(ClassicMatch m, Func<int, byte> pad, int obj, int value, int frames = 45)
    {
        for (int s = 0; s < frames; s++)
        {
            m.Step(new byte[] { pad(s), 0, 0, 0 });
            if ((m.Ram[0x459 + obj] & 0x7F) == value) return s;
        }
        return -1;
    }

    /// <summary>Holding the ball standing, A+B alone is the lift $0E in both modes (T358 machine: rule $0E, ball $8A, height 68): the ball
    /// leaves the feet at step 1 (movement $0A, the team flag cleared), peaks at $44 at step 16 and falls; the player stays on the ground.</summary>
    [SkippableFact]
    public void TheLiftRaisesTheBall()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = Holding(rom);
        foreach (SkillRule rule in new[] { SkillRule.Original, SkillRule.Hack })
        {
            var m = Match(rom, state, rule);
            int peak = 0, peakAt = -1;
            for (int s = 0; s < 30; s++)
            {
                m.Step(new byte[] { (byte)(s < 2 ? A | B : 0), 0, 0, 0 });
                if (s == 0) Assert.Equal(0x0E, m.Ram[0x459] & 0x7F);
                if (s == 1) Assert.Equal((0x0A, 0x00), (m.Ram[0x459 + Ball] & 0x7F, (int)m.Ram[0x52A]));
                if (s >= 1 && s < 27) Assert.Equal(0x0A, m.Ram[0x459 + Ball] & 0x7F);
                if (m.Ram[0x392] > peak) { peak = m.Ram[0x392]; peakAt = s; }
                Assert.Equal(0, m.Ram[0x386]);                                                  // object 0 on the ground
            }
            Assert.Equal((0x44, 16), (peak, peakAt));
        }
    }

    /// <summary>"A+B, then at once B / A": T358 and the original kick the air ($07 at step 6, the ball falls untouched); Hack holds the
    /// press for the whole lift and gives it back when the falling ball is in reach: the kick $07 at step 30 shoots it (ball movement 5 at
    /// 32), A gives $0D at 30. E32.g dropped a press older than 8 frames, so this did nothing (the developer's report).</summary>
    [SkippableFact]
    public void AFollowUpAtOnceMeetsTheFallingBallInHack()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = Holding(rom);
        Assert.Equal(6, First(Match(rom, state, SkillRule.Original), Script(0, B, 0, 3), 0, 0x07));
        Assert.Equal(-1, First(Match(rom, state, SkillRule.Original), Script(0, B, 0, 3), Ball, 0x05));
        foreach (int at in new[] { 3, 8, 14, 20 })
        {
            Assert.Equal(30, First(Match(rom, state, SkillRule.Hack), Script(0, B, 0, at), 0, 0x07));
            Assert.Equal(32, First(Match(rom, state, SkillRule.Hack), Script(0, B, 0, at), Ball, 0x05));
            Assert.Equal(30, First(Match(rom, state, SkillRule.Hack), Script(0, A, 0, at), 0, 0x0D));
        }
        Assert.Equal(26 + 2, First(Match(rom, state, SkillRule.Original), Script(0, B, 0, 26), 0, 0x07));  // in reach: as T358 (step 28)
    }

    /// <summary>Holding the ball, A+B with up held is the jump with the ball ($30, the ball rises with the player, state $C0); in the air
    /// B is the foot volley $37 (ball movement $14), B with forward $38, A the pass $39 (ball movement 4), A held with a direction the
    /// T358 held-pass shot (ball movement $85). Same in both modes and on the T358 machine (step-hold-B-3-N-U, step-walk-B-3-F-UF-12).</summary>
    [SkippableFact]
    public void TheJumpWithTheBallGivesFootHeadPassAndPassShot()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = Holding(rom);
        foreach (SkillRule rule in new[] { SkillRule.Original, SkillRule.Hack })
        {
            var jump = Match(rom, state, rule);
            jump.Step(new byte[] { A | B | Up, 0, 0, 0 });
            Assert.Equal((0x30, 0xC0, 0x80), (jump.Ram[0x459] & 0x7F, (int)jump.Ram[0x486], (int)jump.Ram[0x52A]));
            Chain(rom, state, rule, Up);
        }
    }

    /// <summary>Standing on a loose ball, A+B is the jump $30 that picks the ball up in the air (state $C0, team flag set at step 1); then
    /// the same four follow-ups. T358 machine: step-loose-*.</summary>
    [SkippableFact]
    public void TheJumpOnALooseBallPicksItUp()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = Loose(rom);
        foreach (SkillRule rule in new[] { SkillRule.Original, SkillRule.Hack })
        {
            var jump = Match(rom, state, rule);
            jump.Step(new byte[] { A | B, 0, 0, 0 });
            Assert.Equal(0x30, jump.Ram[0x459] & 0x7F);
            jump.Step(new byte[] { A | B, 0, 0, 0 });
            Assert.Equal((0xC0, 0x80), ((int)jump.Ram[0x486], (int)jump.Ram[0x52A]));
            Chain(rom, state, rule, 0);
        }
    }

    private static void Chain(ClassicPrgRom rom, byte[] state, SkillRule rule, byte abDir)
    {
        Assert.Equal(4, First(Match(rom, state, rule), Script(abDir, B, 0, 4), 0, 0x37));
        Assert.Equal(4, First(Match(rom, state, rule), Script(abDir, B, 0, 4), Ball, 0x14));
        Assert.Equal(4, First(Match(rom, state, rule), Script(abDir, B, Right, 4), 0, 0x38));
        Assert.Equal(4, First(Match(rom, state, rule), Script(abDir, A, 0, 4), 0, 0x39));
        Assert.InRange(First(Match(rom, state, rule), Script(abDir, A, 0, 4), Ball, 0x04), 5, 8);
        var held = Match(rom, state, rule);
        int pass = First(held, Script(abDir, A, Right, 4, 12), Ball, 0x05, 12);
        Assert.InRange(pass, 5, 9);
        Assert.Equal(0x85, held.Ram[0x459 + Ball]);
    }

    /// <summary>E32.i (developer, 2026-12-18): in Hack a holder on the ground ("standing or moving on the ball") shoots from the ball with
    /// a lone B or A, no A+B first: the ROM's jump with the ball $30 starts and the press is its follow-up (B $37 and ball $14, B +
    /// forward $38, A $39 and ball 4, A held with a direction the pass-shot ball $85). Original keeps the ground shot $09 / pass $0A.</summary>
    [SkippableFact]
    public void OnTheBallALoneButtonShootsFromTheBallInHack()
    {
        ClassicPrgRom rom = Rom();
        byte[] state = Holding(rom);
        Func<int, byte> Press(byte button, byte dir, int hold = 2) => s => (byte)(s < hold ? button | dir : 0);
        Assert.Equal(-1, First(Match(rom, state, SkillRule.Original), Press(B, 0), 0, 0x37, 20));
        Assert.InRange(First(Match(rom, state, SkillRule.Original), Press(B, 0), 0, 0x09, 20), 0, 6);
        Assert.InRange(First(Match(rom, state, SkillRule.Original), Press(A, 0), 0, 0x0A, 20), 0, 6);
        OnTheBallChain(rom, state);
    }

    /// <summary>E32.i: just landed from the jump with the ball (movement $02, state $40), a lone B / A shoots from the ball again (Hack).</summary>
    [SkippableFact]
    public void JustLandedOnTheBallALoneButtonShootsInHack()
    {
        ClassicPrgRom rom = Rom();
        var m = Match(rom, Holding(rom), SkillRule.Hack);
        for (int s = 0; s < 17; s++) m.Step(new byte[] { (byte)(s < 2 ? A | B | Up : 0), 0, 0, 0 });
        Assert.Equal((0x02, 0x40), (m.Ram[0x459] & 0x7F, (int)m.Ram[0x486]));
        OnTheBallChain(rom, m.SaveState());
    }

    private static void OnTheBallChain(ClassicPrgRom rom, byte[] state)
    {
        Func<int, byte> Press(byte button, byte dir, int hold = 2) => s => (byte)(s < hold ? button | dir : 0);
        Assert.InRange(First(Match(rom, state, SkillRule.Hack), Press(B, 0), 0, 0x37, 20), 0, 8);
        Assert.InRange(First(Match(rom, state, SkillRule.Hack), Press(B, 0), Ball, 0x14, 20), 0, 9);
        Assert.InRange(First(Match(rom, state, SkillRule.Hack), Press(B, Right, 8), 0, 0x38, 20), 0, 8);   // forward still held at the follow-up
        Assert.InRange(First(Match(rom, state, SkillRule.Hack), Press(A, 0), 0, 0x39, 20), 0, 8);
        Assert.InRange(First(Match(rom, state, SkillRule.Hack), Press(A, 0), Ball, 0x04, 20), 0, 12);
        var held = Match(rom, state, SkillRule.Hack);
        Assert.InRange(First(held, Press(A, Right, 14), Ball, 0x05, 20), 0, 14);
        Assert.Equal(0x85, held.Ram[0x459 + Ball]);
    }

}
