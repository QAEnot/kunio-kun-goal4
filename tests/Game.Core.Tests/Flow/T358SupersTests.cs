using Kunio.Nes.Oracle.T358;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E23.b: the T358 hack's super shots (<see cref="T358Supers"/>, research/notes/T358-SUPERS.md) against the original's.</summary>
public sealed class T358SupersTests
{
    private const int Ball = 12, Owner = 2;

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static ClassicStepState State(ShotRule? rule) =>
        new() { Rules = rule is { } r ? new MatchRules(new MatchConfig(team0: 0, team1: 3, shotRule: r)) : null };

    // Object 2 (side 0, human, facing right) shoots the ball at field X <x> from height <z>; movement $37 is the high shot.
    private static byte[] Shot(int x, int z, byte movement = 0x09, byte difficulty = 2)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4D6] = Owner;
        ram[0x459 + Owner] = (byte)(0x80 | movement);
        ram[0x459 + Ball] = 0x05;
        ram[0x4A3 + Owner] = 0x00;
        ram[0x4B0 + Owner] = 0xFF;
        ram[0x314 + Ball] = (byte)x; ram[0x327 + Ball] = (byte)(x >> 8);
        ram[0x386 + Ball] = (byte)z;
        ram[0x57] = difficulty;
        ram[0x650 + Owner] = 0x08;                                               // human
        ram[0x52C] = 0x00; ram[0x532 + Owner] = 1;                                // Japan, roster 1
        return ram;
    }

    private static (byte Super, byte Zone) Choose(ClassicPrgRom rom, byte[] ram, ShotRule? rule)
    {
        using (ClassicStepState.Enter(State(rule))) ClassicShot.ChooseSuper(ram, Ball, rom);
        return (ram[0x50F], ram[0x1C]);
    }

    [SkippableFact]
    public void ZonesMoveTowardsTheGoal()
    {
        ClassicPrgRom rom = Rom();
        Assert.Equal((byte)0x02, Choose(rom, Shot(0x1A0, 0x40), ShotRule.Original).Super);   // original zone 2 from $160
        Assert.Equal((byte)0x00, Choose(rom, Shot(0x1A0, 0x40), ShotRule.Hack).Super);       // T358 zone 0 up to $1FE
        Assert.Equal((byte)0x02, Choose(rom, Shot(0x1FF, 0x40), ShotRule.Hack).Super);
        Assert.Equal((byte)0x00, Choose(rom, Shot(0x360, 0x40), ShotRule.Original).Super);   // original zone 6 from $350
        Assert.Equal((byte)0x01, Choose(rom, Shot(0x360, 0x40), ShotRule.Hack).Super);       // T358 zone 4 up to $38F
        Assert.Equal((byte)0x00, Choose(rom, Shot(0x390, 0x40), ShotRule.Hack).Super);
    }

    [SkippableFact]
    public void HumanHighShotNeedsLessHeightAtDifficultyTwo()
    {
        ClassicPrgRom rom = Rom();
        byte personal = Choose(rom, Shot(0x240, 0x24, 0x37), ShotRule.Original).Super;
        Assert.Equal((byte)0x05, personal);                                                 // Japan roster 1: super 05
        Assert.Equal((byte)0x00, Choose(rom, Shot(0x240, 0x20, 0x37), ShotRule.Original).Super);
        Assert.Equal(personal, Choose(rom, Shot(0x240, 0x20, 0x37), ShotRule.Hack).Super);
        Assert.Equal((byte)0x00, Choose(rom, Shot(0x240, 0x1F, 0x37), ShotRule.Hack).Super);
        Assert.Equal((byte)0x00, Choose(rom, Shot(0x240, 0x1B, 0x37, difficulty: 1), ShotRule.Hack).Super);   // index 1 stays $1C
    }

    [SkippableFact]
    public void OriginalRuleAndNoRulesChooseAlike()
    {
        ClassicPrgRom rom = Rom();
        for (int x = 0x100; x < 0x3C0; x += 0x18)
            foreach (int z in new[] { 0x10, 0x22, 0x30, 0x40 })
                foreach (byte m in new byte[] { 0x09, 0x37 })
                {
                    byte[] a = Shot(x, z, m), b = Shot(x, z, m);
                    Choose(rom, a, null);
                    Choose(rom, b, ShotRule.Original);
                    Assert.Equal(a, b);
                }
    }

    [SkippableFact]
    public void AnAerialCatchIsNoSuperForTwelveFrames()
    {
        ClassicPrgRom rom = Rom();
        ClassicStepState state = State(ShotRule.Hack);
        T358Supers supers = state.Supers;
        byte[] ram = Shot(0x240, 0x40);
        ram[0x459 + Ball] = 0x91;                                                 // held by its owner
        ram[0x486 + Owner] = 0xD0;                                                // in the air with it
        supers.Tick(ram);
        Assert.Equal((0x0C, Owner, 0xD8, 0x80), (supers.Window, supers.WindowOwner, ram[0x486 + Owner], ram[0x52A] & 0x80));
        ram[0x459 + Ball] = 0x05;
        for (int f = 0; f < 5; f++) supers.Tick(ram);
        Assert.Equal(0x07, supers.Window);
        using (ClassicStepState.Enter(state)) ClassicShot.ChooseSuper(ram, Ball, rom);
        Assert.Equal((0x00, 0x00), (ram[0x50F], ram[0x1C]));                     // zone 0 instead of 2: no super
        Assert.Equal(0, supers.Window);

        for (int f = 0; f < 3; f++)                                               // the window runs out: a super again
        {
            ram[0x459 + Ball] = f == 0 ? (byte)0x91 : (byte)0x05;
            supers.Tick(ram);
        }
        for (int f = 0; f < 12; f++) supers.Tick(ram);
        Assert.Equal(0, supers.Window);
        byte[] later = Shot(0x240, 0x40);
        using (ClassicStepState.Enter(state)) ClassicShot.ChooseSuper(later, Ball, rom);
        Assert.Equal((byte)0x02, later[0x50F]);

        var other = new T358Supers();                                             // a new owner in the window's first frames
        byte[] air = Shot(0x240, 0x40);
        air[0x459 + Ball] = 0x91; air[0x486 + Owner] = 0xD8;
        other.Tick(air);
        air[0x459 + Ball] = 0x05; air[0x4D6] = 4;
        other.Tick(air);
        Assert.Equal(0, other.Window);
    }

    [SkippableFact]
    public void TheSkillJumpOneTouchShootsTheTeamsWay()
    {
        ClassicPrgRom rom = Rom();
        ClassicStepState state = State(ShotRule.Hack);
        byte[] ram = Shot(0x240, 0x40, 0x5B);
        ram[0x4A3 + Owner] = 0x80;                                                // turned left in the air
        state.Supers.OneTouch(ram);
        Assert.True(state.Supers.ForcedFacing);
        using (ClassicStepState.Enter(state)) ClassicShot.ChooseSuper(ram, Ball, rom);
        Assert.Equal(0x00, ram[0x4A3 + Ball]);                                    // side 0 attacks right
        Assert.False(state.Supers.ForcedFacing);
        byte[] plain = Shot(0x240, 0x40, 0x09);
        state.Supers.OneTouch(plain);
        Assert.False(state.Supers.ForcedFacing);
    }

    [Fact]
    public void StateRoundTripsAndRejectsUnknownBytes()
    {
        var supers = new T358Supers();
        Assert.False(supers.Active);
        supers.Load(new byte[] { 0x0B, 4, 1 });
        var bytes = new byte[T358Supers.Size];
        supers.Save(bytes);
        Assert.Equal(new byte[] { 0x0B, 4, 1 }, bytes);
        Assert.True(supers.Active);
        Assert.Throws<ArgumentException>(() => supers.Load(new byte[] { 0x0D, 0, 0 }));
        Assert.Throws<ArgumentException>(() => supers.Load(new byte[] { 0, 13, 0 }));
        Assert.Throws<ArgumentException>(() => supers.Load(new byte[] { 0, 0, 2 }));
        supers.Clear();
        Assert.False(supers.Active);
    }

    // Enter 1C:8006 with the registers and pointer set by 09:BDE3 and the bank
    // wrapper. $808F is the FF handler calling ($32) = $BCE3 (next shot).
    [SkippableTheory]
    [InlineData(0x08, 30, 0x2E)]
    [InlineData(0x15, 6, 0x0D)]
    [InlineData(0x0E, 6, 0x14)]
    [InlineData(0x14, 8, 0x0E)]
    [InlineData(0x25, 3, 0x26)]
    [InlineData(0x27, 4, 0x1D)]
    public void PhaseEndMatchesT358Interpreter(int id, int duration, int next)
    {
        ClassicPrgRom rom = Rom();
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        var machine = new T358Machine(File.ReadAllBytes(path));
        machine.Write(0x8000, 6);
        machine.Write(0x8001, 0x1C);
        machine.Write(0x8000, 7);
        machine.Write(0x8001, 0x1F);
        machine.Poke(0x31, 0x83);
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x50F] = (byte)(id | 0x80);
        using var scope = ClassicStepState.Enter(State(ShotRule.Hack));
        for (int tick = 1; tick <= duration + 1; tick++)
        {
            var cpu = machine.Cpu;
            cpu.X = Ball;
            cpu.A = (byte)(id | 0x80);
            cpu.PC = 0x8006;
            for (int i = 0; i < 256 && cpu.PC != 0x8081 && cpu.PC != 0x808F; i++) cpu.Step();
            Assert.Equal(tick <= duration ? 0x8081 : 0x808F, cpu.PC);
            ClassicShot.Animate(ram, Ball, rom);
            Assert.Equal(cpu.PC == 0x808F ? next : (id | 0x80), ram[0x50F]);
        }
    }

    [SkippableFact]
    public void ChainsFollowTheHacksTable()
    {
        ClassicPrgRom rom = Rom();
        byte Next(byte super, ShotRule rule, int z = 0, int timer = 0)
        {
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x50F] = super; ram[0x386 + Ball] = (byte)z; ram[0x4C9] = (byte)timer;
            using (ClassicStepState.Enter(State(rule))) ClassicShot.NextSuper(ram, Ball, rom);
            return ram[0x50F];
        }

        Assert.Equal((byte)0x04, Next(0x08, ShotRule.Original));
        Assert.Equal((byte)0x2E, Next(0x08, ShotRule.Hack));
        Assert.Equal((byte)0x12, Next(0x11, ShotRule.Original));
        Assert.Equal((byte)0x2F, Next(0x11, ShotRule.Hack));
        Assert.Equal((byte)0x2C, Next(0x12, ShotRule.Hack));
        Assert.Equal((byte)0x18, Next(0x23, ShotRule.Original));
        Assert.Equal((byte)0x23, Next(0x23, ShotRule.Hack));                       // ends: $050F stays, power cleared
        Assert.Equal((byte)0x2F, Next(0x2F, ShotRule.Hack, z: 8));                 // bit 7: waits while in the air after the timer
        Assert.Equal((byte)0x30, Next(0x2F, ShotRule.Hack));
        Assert.Equal((byte)0x30, Next(0x30, ShotRule.Hack));                       // $FF: held
        Assert.Equal((byte)0x2A, Next(0x05, ShotRule.Hack));                       // unchanged entries: the original's
    }

    [SkippableFact]
    public void NewSupersTakeTheirSubtypeAndAnOriginalScript()
    {
        ClassicPrgRom rom = Rom();
        foreach ((byte super, byte subtype) in new[] { ((byte)0x2C, (byte)3), ((byte)0x2E, (byte)4), ((byte)0x2F, (byte)1), ((byte)0x30, (byte)3), ((byte)0x08, (byte)5) })
        {
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x50F] = super; ram[0x4A3 + Ball] = 0;
            using (ClassicStepState.Enter(State(ShotRule.Hack))) ClassicShot.SuperPhysics(ram, Ball, rom);
            Assert.Equal(subtype, ram[0x510]);
        }

        Assert.Equal((byte)0x84, T358Supers.Script(0xAE));
        Assert.Equal((byte)0x12, T358Supers.Script(0x2F));
        Assert.Equal((byte)0x13, T358Supers.Script(0x2C));
        Assert.Equal((byte)0x05, T358Supers.Script(0x05));
    }

    /// <summary>A match of each rule runs 3000 steps of random pads without leaving the ported code.</summary>
    [SkippableTheory]
    [InlineData(ShotRule.Original)]
    [InlineData(ShotRule.Hack)]
    public void MatchesRunWithEitherRule(ShotRule rule)
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(1, 1, team0: 0, team1: 1, shotRule: rule);
        var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, 0x1357).Ram) { Rules = new MatchRules(config) };
        var random = new Random(5);
        byte pad0 = 0, pad1 = 0;
        for (int s = 0; s < 3000; s++)
        {
            if (s % 10 == 0) { pad0 = (byte)random.Next(256); pad1 = (byte)random.Next(256); }
            match.Step(new byte[] { pad0, pad1, 0, 0 });
        }
    }
}
