using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E32.j: jump onto the rolling ball on the way down. Picking it up on ascent leaves it at the feet.</summary>
public sealed class BallShotStandingTests
{
    private const byte A = 0x80, B = 0x40, Right = 1, Left = 2, Down = 4, Up = 8;
    private static readonly byte[] Directions = { Right, Left, Up, Down, Up | Right, Up | Left, Down | Left, Down | Right };

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static void Step(ClassicMatch m, int input) => m.Step(new byte[] { (byte)input, 0, 0, 0 });

    private static byte[] Landing(ClassicPrgRom rom, int team = 0)
    {
        var config = new MatchConfig(1, 0, team0: team, team1: 3);
        var m = MatchStarter.Start(config, rom, 0x2468).Match(rom, new MatchRules(config));
        for (int s = 0; s <= 181; s++)
            Step(m, s is >= 120 and < 125 ? A : s is 166 or 167 ? A | B : 0);
        Assert.Equal((0, 0xD0, 0x12), ((int)m.Ram[0x4D6], (int)m.Ram[0x486], m.Ram[0x465] & 127));
        byte[] state = m.SaveState();
        // Keep defenders away during the input sweeps.
        for (int o = 1; o < 10; o += 2) { state[0x314 + o] = 0x20; state[0x327 + o] = 3; }
        return state;
    }

    private static ClassicMatch Match(ClassicPrgRom rom, byte[] start, SkillRule rule = SkillRule.Hack) =>
        new(rom, start) { Rules = new MatchRules(new MatchConfig(1, 0, team0: 0, team1: 3, skillRule: rule)) };

    private static byte[] Stand(ClassicPrgRom rom, byte[] landing, int delay = 8)
    {
        var m = Match(rom, landing);
        for (int i = 0; i < delay; i++) Step(m, 0);
        if (delay >= 7)
        {
            Assert.Equal((0x50, 0x11), ((int)m.Ram[0x486], m.Ram[0x465] & 127));
            Assert.True(m.Ram[0x386] > m.Ram[0x392]);
        }
        return m.SaveState();
    }

    private static void Kick(ClassicMatch m, int input, int action, int ball, int hold = 2, int aim = 0)
    {
        m.Facts = [];
        int initialHeight = m.Ram[0x386], peak = initialHeight;
        bool started = false;
        for (int i = 0; i < 20; i++)
        {
            Step(m, (i < hold ? input : 0) | aim);
            int move = m.Ram[0x459] & 127;
            Assert.False(move is 0x30 or 0x57, "Only A+B should start a full jump");
            started |= move == action;
            peak = Math.Max(peak, m.Ram[0x386]);
            if (m.Ram[0x465] is not (0x84 or 0x85)) continue;
            Assert.True(started && peak > initialHeight, $"Expected hop {action:X2}, got {move:X2}");
            Assert.Equal(ball, m.Ram[0x465]);
            var kick = Assert.Single(m.Facts.Where(f => f.Action is MatchAction.Pass or MatchAction.Shot or MatchAction.PassShot));
            Assert.Equal(action != 0x39 ? MatchAction.Shot : ball == 0x85 ? MatchAction.PassShot : MatchAction.Pass, kick.Action);
            Assert.Equal(0, kick.Player);
            if (action == 0x37) Assert.True(m.Ram[0x392] < m.Ram[0x386]); // ball at the foot
            if (action == 0x38) Assert.True(m.Ram[0x392] > m.Ram[0x386]); // ball raised for the header
            return;
        }
        Assert.Fail($"No kick for {input:X2}, movement {m.Ram[0x459]:X2}, state {m.Ram[0x486]:X2}");
    }

    [SkippableFact]
    public void FootAndHeaderFromLandingStandingWalkingAndRunning()
    {
        var rom = Rom();
        foreach (int team in new[] { 0, 5 }) // Brazil has High Jump.
        {
            var landing = Landing(rom, team);
            foreach (int wait in Enumerable.Range(0, 16))
            {
                var state = Stand(rom, landing, wait);
                Kick(Match(rom, state), B, 0x37, 0x85, 1);
                Kick(Match(rom, state), B | Right, 0x38, 0x85);
                Kick(Match(rom, state), B | Up, 0x38, 0x85, 1);
                Kick(Match(rom, state), A, 0x39, 0x84, 1);
                Kick(Match(rom, state), A, 0x39, 0x85, 14);
            }
            var atop = Stand(rom, landing);
            foreach (byte dir in Directions)
            {
                Kick(Match(rom, atop), B | dir, 0x38, 0x85, 1);
                Kick(Match(rom, atop), B, 0x38, 0x85, 8, dir);
            }
            foreach (bool run in new[] { false, true })
            {
                var moving = Match(rom, atop);
                for (int s = 0; s < 8; s++) Step(moving, run && s == 1 ? 0 : Right);
                Assert.Equal(run ? 0x58 : 0x50, moving.Ram[0x486]);
                Kick(Match(rom, moving.SaveState()), B, 0x37, 0x85);
                Kick(Match(rom, moving.SaveState()), B, 0x38, 0x85, 2, Right);
                Kick(Match(rom, moving.SaveState()), A, 0x39, 0x84);
                Kick(Match(rom, moving.SaveState()), A, 0x39, 0x85, 14, Right);
            }
        }
    }

    [SkippableFact]
    public void PassAndHeldPassUseGroundAiming()
    {
        var rom = Rom();
        var landing = Landing(rom);
        foreach (int wait in new[] { 8, 9, 10, 11 })
        foreach (byte dir in Directions)
        {
            var state = Stand(rom, landing, wait);
            var tap = Match(rom, state);
            Kick(tap, A, 0x39, 0x84, 2, dir);
            var held = Match(rom, state);
            Kick(held, A, 0x39, 0x85, 14, dir);
            Assert.Equal(0x10, held.Passes.Float);
            int angle = rom.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xB727 + dir)));
            Assert.Equal(angle, tap.Ram[0x67E]);
            Assert.Equal(angle, held.Ram[0x67E]);
            Assert.Equal((dir & Right) != 0 ? 1 : (dir & Left) != 0 ? -1 : 0, Math.Sign((sbyte)held.Ram[0x402]));
            Assert.Equal((dir & Down) != 0 ? 1 : (dir & Up) != 0 ? -1 : 0, Math.Sign((sbyte)held.Ram[0x41E]));
        }
    }

    [SkippableFact]
    public void AimAtReleaseMatchesGroundEvenAfterChangingDirection()
    {
        var rom = Rom();
        var ground = BallShotFromTheBallTests.Holding(rom);
        var atop = Stand(rom, Landing(rom));
        foreach (byte dir in Directions)
        foreach (bool held in new[] { false, true })
        {
            (byte Aim, byte Spin) Launch(byte[] state)
            {
                var match = Match(rom, state);
                for (int i = 0; i < 12; i++)
                {
                    // Change aim two steps after the tap or hold gesture was recognized.
                    Step(match, (held || i < 2 ? A : 0) | (i < (held ? 6 : 4) ? Left : dir));
                    if ((match.Ram[0x465] & 127) is not (4 or 5 or 7)) continue;
                    Assert.Equal(held, match.Passes.Float > 0);
                    return (match.Ram[0x67E], match.Passes.Spin);
                }
                throw new InvalidOperationException("The ball did not leave the passer.");
            }
            Assert.Equal(Launch(ground), Launch(atop));
        }

        // A new direction on a counter tick can leave the old A count set. A released A still passes.
        var late = Match(rom, atop);
        for (int i = 0; i <= 5; i++) Step(late, (i < 2 ? A : 0) | (i < 5 ? Left : Right));
        Assert.Equal(0x84, late.Ram[0x465]);
        Assert.Equal(0x40, late.Ram[0x67E]);
    }

    [SkippableFact]
    public void PassSurvivesRollbackAndUsesTheOwnersPad()
    {
        var rom = Rom();
        var state = Stand(rom, Landing(rom));
        var humans = new HumanControl();
        humans.SetObject(1, 2);
        humans.SetObject(5, 0);
        humans.SetObject(7, 4);
        HumanSetup.Apply(state.AsSpan(0, ClassicMatch.StateSize), humans);
        var m = Match(rom, state);
        m.Humans = humans;
        var inputs = new byte[HumanControl.Humans];
        inputs[4] = A;
        inputs[6] = Left;
        for (int s = 0; s < 5; s++) m.Step(inputs);
        Assert.Equal(0x39, m.Ram[0x459] & 127);
        byte[] snapshot = m.SaveState();
        var replay = Match(rom, snapshot);
        var released = Match(rom, snapshot);
        var tap = (byte[])inputs.Clone();
        tap[4] = 0;
        for (int s = 0; s < 3; s++)
        {
            m.Step(inputs);
            replay.Step(inputs);
            released.Step(tap);
            Assert.Equal(m.Hash(), replay.Hash());
        }
        Assert.Equal(0x85, replay.Ram[0x465]);
        Assert.Equal(0x84, released.Ram[0x465]);
        Assert.Equal(m.Ram[0x4A3] >= 0x80 ? -1 : 1, Math.Sign((sbyte)m.Ram[0x402]));
    }

    [SkippableFact]
    public void OriginalAndManualJumpStayAvailable()
    {
        var rom = Rom();
        var landing = Landing(rom);
        var state = Stand(rom, landing);
        foreach (int button in new[] { A, B })
        {
            var m = Match(rom, state, SkillRule.Original);
            for (int i = 0; i < 10; i++) Step(m, button);
            Assert.Equal(0x50, m.Ram[0x486]);
        }
        var jump = Match(rom, state);
        Step(jump, A);
        Step(jump, A | B);
        Assert.Equal(0x30, jump.Ram[0x459] & 127);
        var early = Match(rom, landing);
        Step(early, A | B);
        Step(early, 0);
        Assert.Equal(0x30, early.Ram[0x459] & 127);
    }
}
