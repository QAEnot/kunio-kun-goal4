using System;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E32.c: the T358 hack's skill check 0D:A03F and its flags (<see cref="T358Skills"/>, research/notes/T358-SKILLS.md T1-T5,
/// chains of the machine probe in tasks/E32-t358-skills/b-probe/NOTES.md) against the original's 06:A03F.</summary>
public sealed class T358SkillsTests
{
    private const byte Left = 0x02, Right = 0x01, Up = 0x08, A = 0x80, B = 0x40;

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    internal static ClassicStepState State(SkillRule? rule)
    {
        if (rule is not { } r) return new ClassicStepState();
        var c = new MatchConfig(team0: 0, team1: 3);
        return new ClassicStepState { Rules = new MatchRules(c.HalfSeconds, c.Overtime, c.OvertimeSeconds, c.Penalties, skillRule: r) };
    }

    private static byte[] Ram(int x, byte skills, byte state)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4F1 + x] = skills;
        ram[0x486 + x] = state;
        ram[0x4D6] = 0x0C;
        return ram;
    }

    // 06/0D:A03F with A = action, Y = bit; the new movement or -1.
    private static int Skill(ClassicPrgRom rom, ClassicStepState state, byte[] ram, int x, int action, int bit)
    {
        ram[0x459 + x] = (byte)action;
        using (ClassicStepState.Enter(state))
            return ClassicAirMovement.Skill(ram, x, action, bit, rom) ? ram[0x459 + x] : -1;
    }

    [Fact]
    public void DefaultsAndSnapshotBytes()
    {
        Assert.Equal(SkillRule.Hack, new MatchRules(new MatchConfig(team0: 0, team1: 3)).SkillRule);
        var skills = new T358Skills();
        Assert.False(skills.Active);
        skills.SetVolley(11, true);
        skills.Spinner = 1;
        var bytes = new byte[T358Skills.Size];
        skills.Save(bytes);
        Assert.Equal(new byte[] { 0x00, 0x08, 0x01 }, bytes);
        var back = new T358Skills();
        back.Load(bytes);
        Assert.True(back.Volley(11) && !back.Volley(0) && back.Spinner == 1 && back.Active);
        Assert.Throws<ArgumentException>(() => back.Load(new byte[] { 0, 0x10, 0 }));
        Assert.Throws<ArgumentException>(() => back.Load(new byte[] { 0, 0, 2 }));
        back.Clear();
        Assert.False(back.Active);
    }

    [SkippableFact]
    public void SnapshotCarriesTheSkillState()
    {
        ClassicPrgRom rom = Rom();
        var match = new ClassicMatch(rom, new byte[ClassicMatch.StateSize]);
        byte[] snapshot = match.SaveState();
        Assert.Equal(ClassicMatch.SnapshotSize, snapshot.Length);
        snapshot[ClassicMatch.SnapshotSize - 3] = 0x05;                          // objects 0 and 2 flagged
        snapshot[ClassicMatch.SnapshotSize - 1] = 0x01;                          // $0785
        ulong before = match.Hash();
        match.LoadState(snapshot);
        Assert.Equal(snapshot, match.SaveState());
        Assert.NotEqual(before, match.Hash());
        snapshot[ClassicMatch.SnapshotSize - 1] = 0x02;
        Assert.Throws<ArgumentException>(() => match.LoadState(snapshot));
    }

    [SkippableFact]
    public void UnchangedChecksMatchTheOriginal()
    {
        ClassicPrgRom rom = Rom();
        foreach (SkillRule? rule in new SkillRule?[] { null, SkillRule.Original, SkillRule.Hack })
        {
            Assert.Equal(0x2F, Skill(rom, State(rule), Ram(0, 0x80, 0x48), 0, 0x24, 0));   // dodge
            Assert.Equal(-1, Skill(rom, State(rule), Ram(0, 0x7F, 0x48), 0, 0x24, 0));
            Assert.Equal(0x58, Skill(rom, State(rule), Ram(0, 0x40, 0x80), 0, 0x19, 1));   // knee
            Assert.Equal(-1, Skill(rom, State(rule), Ram(0, 0xBF, 0x80), 0, 0x19, 1));
            Assert.Equal(0x57, Skill(rom, State(rule), Ram(0, 0x04, 0x40), 0, 0x30, 5));   // high jump
            Assert.Equal(-1, Skill(rom, State(rule), Ram(0, 0x04, 0x08), 0, 0x30, 5));
            Assert.Equal(-1, Skill(rom, State(rule), Ram(0, 0xFB, 0x40), 0, 0x30, 5));
        }
    }

    [SkippableFact]
    public void JumpVolleyNeedsTheFlagNotTheBitOrTheWind()
    {
        ClassicPrgRom rom = Rom();
        // The original: bit $20 (or wind 2) and a runner: $32 -> $4C, $33/$34 -> $48.
        Assert.Equal(0x4C, Skill(rom, State(null), Ram(0, 0x20, 0x88), 0, 0x32, 2));
        byte[] windy = Ram(0, 0x00, 0x88); windy[0x5FC] = 2;
        Assert.Equal(0x48, Skill(rom, State(null), windy, 0, 0x34, 2));
        Assert.Equal(-1, Skill(rom, State(null), Ram(0, 0x00, 0x88), 0, 0x32, 2));

        // T358 ($A09B): the bit and the wind do nothing; the flag $0740+X passes once, $32 -> $48, $34 -> $4C, no state check.
        ClassicStepState hack = State(SkillRule.Hack);
        Assert.Equal(-1, Skill(rom, hack, Ram(0, 0xFF, 0x88), 0, 0x32, 2));
        windy = Ram(0, 0xFF, 0x88); windy[0x5FC] = 2;
        Assert.Equal(-1, Skill(rom, hack, windy, 0, 0x34, 2));
        hack.Skills.SetVolley(0, true);
        Assert.Equal(0x48, Skill(rom, hack, Ram(0, 0x00, 0x80), 0, 0x32, 2));
        Assert.False(hack.Skills.Volley(0));
        Assert.Equal(-1, Skill(rom, hack, Ram(0, 0x00, 0x80), 0, 0x32, 2));
        hack.Skills.SetVolley(0, true);
        Assert.Equal(0x4C, Skill(rom, hack, Ram(0, 0x00, 0x80), 0, 0x34, 2));
        hack.Skills.SetVolley(0, true);
        Assert.Equal(-1, Skill(rom, hack, Ram(0, 0x00, 0x80), 0, 0x33, 2));      // cleared even without a match
        Assert.False(hack.Skills.Volley(0));
    }

    // 09:$BD45 after the router stored <action> for object <x> with pad bits <pad>.
    private static (byte Action, bool Flag) Gate(T358Skills skills, int x, int action, byte pad, byte state, int wind, int roster = 1, int team = 0, byte mode = 0x42)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x479 + x] = (byte)action;
        ram[0x1D] = pad;
        ram[0x486 + x] = state;
        ram[0x5FC] = (byte)wind;
        ram[0x532 + x] = (byte)roster;
        ram[0x52C + (x & 1)] = (byte)team;
        ram[0x57] = mode;
        skills.Gate(ram, x);
        return (ram[0x479 + x], skills.Volley(x));
    }

    [Fact]
    public void JumpVolleyFlagFollowsWindSadzhiAndDirection()
    {
        var s = new T358Skills();
        // Wind 0: only Sadzhi (team type 0, roster 2), probe: B + left in a jump -> $32, flag 1.
        Assert.Equal(((byte)0x32, true), Gate(s, 0, 0x33, (byte)(B | Left), 0x80, 0, roster: 2));
        Assert.Equal(((byte)0x33, false), Gate(s, 0, 0x33, (byte)(B | Left), 0x80, 0, roster: 1));
        Assert.Equal(((byte)0x33, false), Gate(s, 0, 0x33, (byte)(B | Left), 0x80, 0, roster: 2, team: 3));
        // Wind 1: a running jump only; wind 2: standing too.
        Assert.Equal(((byte)0x32, false), Gate(s, 0, 0x32, Left, 0x80, 1));
        Assert.Equal(((byte)0x32, true), Gate(s, 0, 0x32, Left, 0x88, 1));
        Assert.Equal(((byte)0x34, true), Gate(s, 0, 0x42, Left, 0x80, 2));
        Assert.Equal(((byte)0x34, true), Gate(s, 0, 0x35, Left, 0x80, 2));
        Assert.Equal(((byte)0x32, true), Gate(s, 0, 0x3B, Left, 0x80, 2));
        // B + right (away from the own goal) for object 0, two directions, none, on the ground: flag 0, action kept.
        Assert.Equal(((byte)0x34, false), Gate(s, 0, 0x34, (byte)(B | Right), 0x80, 2));
        Assert.Equal(((byte)0x34, false), Gate(s, 0, 0x34, (byte)(Left | Up), 0x80, 2));
        Assert.Equal(((byte)0x34, false), Gate(s, 0, 0x34, B, 0x80, 2));
        Assert.Equal(((byte)0x34, false), Gate(s, 0, 0x34, Left, 0x08, 2));
        // Object 1 (side 1): right is towards its goal; `$57` bit 5 flips odd objects.
        Assert.Equal(((byte)0x32, true), Gate(s, 1, 0x33, Right, 0x80, 2));
        Assert.Equal(((byte)0x33, false), Gate(s, 1, 0x33, Left, 0x80, 2));
        Assert.Equal(((byte)0x32, true), Gate(s, 1, 0x33, Left, 0x80, 2, mode: 0x62));
        // Other actions leave the flag.
        s.SetVolley(4, true);
        Assert.Equal(((byte)0x22, true), Gate(s, 4, 0x22, Right, 0x00, 0));
    }

    [SkippableFact]
    public void DrillKeepsOnlyThe31And42Routes()
    {
        ClassicPrgRom rom = Rom();
        (int Action, int Original, int Hack)[] cases =
        {
            (0x31, 0x4A, 0x4A), (0x42, 0x4E, 0x4E), (0x22, 0x4A, -1), (0x3B, 0x50, -1), (0x23, 0x51, -1),
        };
        foreach (var (action, original, hack) in cases)
        {
            Assert.Equal(original, Skill(rom, State(null), Ram(0, 0x08, 0x88), 0, action, 4));
            Assert.Equal(hack, Skill(rom, State(SkillRule.Hack), Ram(0, 0x08, 0x88), 0, action, 4));
            Assert.Equal(-1, Skill(rom, State(SkillRule.Hack), Ram(0, 0x08, 0x80), 0, action, 4));   // state $08 still needed
            Assert.Equal(-1, Skill(rom, State(SkillRule.Hack), Ram(0, 0xF7, 0x88), 0, action, 4));   // the bit still needed
        }
    }

    [SkippableFact]
    public void SpinnerSetsTheCounterForOneFrame()
    {
        ClassicPrgRom rom = Rom();
        ClassicStepState original = State(SkillRule.Original), hack = State(SkillRule.Hack);
        Assert.Equal(0x5C, Skill(rom, original, Ram(10, 0x10, 0x00), 10, 0x41, 3));
        Assert.Equal(0, original.Skills.Spinner);
        Assert.Equal(-1, Skill(rom, hack, Ram(10, 0xEF, 0x00), 10, 0x41, 3));
        Assert.Equal(0, hack.Skills.Spinner);
        Assert.Equal(0x5C, Skill(rom, hack, Ram(10, 0x10, 0x00), 10, 0x41, 3));
        Assert.Equal(1, hack.Skills.Spinner);
        hack.Skills.Tick();
        Assert.Equal(0, hack.Skills.Spinner);
        hack.Skills.Tick();
        Assert.Equal(0, hack.Skills.Spinner);
    }

    [SkippableFact]
    public void KrutyshkaDropsTheOwnerConditionAndLaunches()
    {
        ClassicPrgRom rom = Rom();
        // Opponent keeper 11 holding the ball without $0690 bit 7: the original refuses, T358 jumps.
        byte[] Keeper() { byte[] r = Ram(0, 0x02, 0x08); r[0x4D6] = 0x0B; return r; }
        Assert.Equal(-1, Skill(rom, State(null), Keeper(), 0, 0x30, 6));
        byte[] ram = Keeper();
        Assert.Equal(0x5B, Skill(rom, State(SkillRule.Hack), ram, 0, 0x30, 6));
        byte[] launched = Keeper();
        ClassicVerticalMotion.Launch(launched, 0, 1, rom);                     // 9B60 with A = 1
        launched[0x459] = 0x5B; launched[0x1C] = 0x30; launched[0x1D] = 6;
        launched[0x0C] = ram[0x0C]; launched[0x0D] = ram[0x0D];
        Assert.Equal(launched, ram);
        // A field carrier: both; a teammate carrier, `$5C` bit 6 or the bit clear: neither.
        byte[] Carrier(int owner, byte skills = 0x02, byte mode = 0) { byte[] r = Ram(0, skills, 0x08); r[0x4D6] = (byte)owner; r[0x5C] = mode; return r; }
        Assert.Equal(0x5B, Skill(rom, State(null), Carrier(3), 0, 0x52, 6));
        Assert.Equal(0x5B, Skill(rom, State(SkillRule.Hack), Carrier(3), 0, 0x52, 6));
        Assert.Equal(-1, Skill(rom, State(SkillRule.Hack), Carrier(2), 0, 0x30, 6));
        Assert.Equal(-1, Skill(rom, State(SkillRule.Hack), Carrier(3, mode: 0x40), 0, 0x30, 6));
        Assert.Equal(-1, Skill(rom, State(SkillRule.Hack), Carrier(3, skills: 0xFD), 0, 0x30, 6));
    }

    [SkippableFact]
    public void LightningProtectionIsNotGivenByTheCondition()
    {
        ClassicPrgRom rom = Rom();
        foreach (SkillRule? rule in new SkillRule?[] { null, SkillRule.Hack })
        {
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x57] = 0x80;                                                     // the condition mode, team 0 type 0
            for (int n = 0; n < 0x10; n++) ram[0x5D5 + n] = 0x48;                 // condition bit 6 for everyone
            using (ClassicStepState.Enter(State(rule))) ClassicTeamStats.Run(ram, rom);
            for (int x = 0; x < 0x0C; x += 2)
                Assert.Equal(rule == null, (ram[0x4F1 + x] & 0x01) != 0);
        }
    }
}
