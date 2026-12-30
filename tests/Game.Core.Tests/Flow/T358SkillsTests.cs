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
        Assert.Equal(new byte[] { 0x00, 0x08, 0x01, 0, 0, 0, 0 }, bytes);
        var back = new T358Skills();
        back.Load(bytes);
        Assert.True(back.Volley(11) && !back.Volley(0) && back.Spinner == 1 && back.Active);
        Assert.Throws<ArgumentException>(() => back.Load(new byte[] { 0, 0xD0, 0, 0, 0, 0, 0 })); // invalid stand passer
        Assert.Throws<ArgumentException>(() => back.Load(new byte[] { 0, 0, 0, 0x29, 0, 0, 0 }));   // E32.g: 9 frames
        Assert.Throws<ArgumentException>(() => back.Load(new byte[] { 0, 0, 0, 0x08, 0, 0, 0 }));   // no button
        Assert.Throws<ArgumentException>(() => back.Load(new byte[] { 0, 0, 0, 0xA1, 0, 0, 0 }));   // obsolete E32.i jump
        Assert.Throws<ArgumentException>(() => back.Load(new byte[] { 0, 0, 2, 0, 0, 0, 0 }));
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
        snapshot[ClassicMatch.SnapshotSize - 7] = 0x05;                          // objects 0 and 2 flagged
        snapshot[ClassicMatch.SnapshotSize - 5] = 0x01;                          // $0785
        snapshot[ClassicMatch.SnapshotSize - 1] = 0x41;                          // E32.g/h: pad 3, A waiting for the lifted ball
        ulong before = match.Hash();
        match.LoadState(snapshot);
        Assert.Equal(snapshot, match.SaveState());
        Assert.NotEqual(before, match.Hash());
        snapshot[ClassicMatch.SnapshotSize - 1] = 0x46;                          // E32.h: no frame count any more
        Assert.Throws<ArgumentException>(() => match.LoadState(snapshot));
        snapshot[ClassicMatch.SnapshotSize - 1] = 0x41;
        snapshot[ClassicMatch.SnapshotSize - 5] = 0x02;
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
            var bot = Ram(0, 0x40, 0x80);
            bot[0x650] = 0x80;
            Assert.Equal(0x58, Skill(rom, State(rule), bot, 0, 0x19, 1));   // AI knee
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
        var ram = new byte[ClassicMatch.StateSize];
        hack.Skills.Tick(ram);
        Assert.Equal(0, hack.Skills.Spinner);
        hack.Skills.Tick(ram);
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
    // E32.d ------------------------------------------------------------------------------------------------------------------

    // Pad 0 routes object <obj> (human) with <hold> held; returns the stored action ($0479 bit 7 set: nothing stored).
    private static byte Route(ClassicPrgRom rom, ClassicStepState state, byte[] ram, int obj, byte hold)
    {
        ram[0x568] = (byte)obj;
        ram[0x650 + obj] = 0x08;
        ram[0x479 + obj] = 0x80;
        ram[0x04] = hold;
        ram[0x08] = hold;
        for (int frame = 0; frame < 10 && ram[0x479 + obj] >= 0x80; frame++)   // a lone A or B waits for its partner (A+B window)
        {
            using (ClassicStepState.Enter(state)) ClassicPadRouter.Route(ram, 0, rom);
            ram[0x08] = 0;
        }
        return ram[0x479 + obj];
    }

    // Object 0 holding the ball on the ground (context 2: its side's $052A bit 7; class 0), on screen.
    private static byte[] Holder()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4D6] = 0;
        ram[0x52A] = 0x80;
        ram[0x67A] = 0x0F;
        ram[0x486] = 0x40;
        ram[0x459] = 0x81;
        ram[0xD9] = 1;
        return ram;
    }

    /// <summary>Developer, 2026-12-18: the high jump is A+B with a diagonal while holding the ball: pad rule 1 (A+B with up/down)
    /// of the holder's table 04:B7AD gives $30, and A03F Y = 5 turns it into $57 for bit $04; A+B with left/right alone is $10.</summary>
    [SkippableFact]
    public void HighJumpIsAPlusBWithUpOrDownWhileHoldingTheBall()
    {
        ClassicPrgRom rom = Rom();
        foreach (SkillRule? rule in new SkillRule?[] { null, SkillRule.Hack })
        {
            Assert.Equal(0x30, Route(rom, State(rule), Holder(), 0, (byte)(A | B | Up | Right)));
            Assert.Equal(0x30, Route(rom, State(rule), Holder(), 0, (byte)(A | B | Up)));
            Assert.Equal(0x10, Route(rom, State(rule), Holder(), 0, (byte)(A | B | Right)));
            Assert.Equal(0x57, Skill(rom, State(rule), Ram(0, 0x04, 0x40), 0, 0x30, 5));
        }
    }

    /// <summary>Probe: running on a loose ball, B + up: rule $31 (T358 08:$8820 from rule 8 = $07) -> A03F Y = 4 -> $4A; the
    /// original gives $07 there. Off screen ($D9 = 0, T358's `$7A40`) the hack gives $11.</summary>
    [SkippableFact]
    public void DrillFromTheLooseBallWithUpOrDown()
    {
        ClassicPrgRom rom = Rom();
        byte[] Runner(bool onScreen)
        {
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x4D6] = 0x0C;
            ram[0x67A] = 0x0F;                                                     // context 0: nobody holds the ball
            ram[0x486] = 0x08;
            ram[0x459] = 0x88;
            ram[0xD9] = onScreen ? (byte)1 : (byte)0;
            return ram;
        }
        Assert.Equal(0x07, Route(rom, State(null), Runner(true), 0, (byte)(B | Up)));
        Assert.Equal(0x07, Route(rom, State(SkillRule.Original), Runner(true), 0, (byte)(B | Up)));
        Assert.Equal(0x31, Route(rom, State(SkillRule.Hack), Runner(true), 0, (byte)(B | Up)));
        Assert.Equal(0x11, Route(rom, State(SkillRule.Hack), Runner(false), 0, (byte)(B | Up)));
        Assert.Equal(0x31, Route(rom, State(SkillRule.Hack), Runner(true), 0, (byte)(B | Right)));   // towards: rule 9, as the original
        Assert.Equal(0x11, Route(rom, State(SkillRule.Hack), Runner(false), 0, (byte)(B | Right)));  // $BD2B
        Assert.Equal(0x31, Route(rom, State(null), Runner(false), 0, (byte)(B | Right)));
        // Landing ($02): T358's entry $0B is $07, the original's $31.
        byte[] landing = Runner(true); landing[0x459] = 0x82; landing[0x486] = 0x08;
        Assert.Equal(0x31, Route(rom, State(null), (byte[])landing.Clone(), 0, B));
        Assert.Equal(0x07, Route(rom, State(SkillRule.Hack), landing, 0, B));
    }

    [Fact]
    public void KeeperLandingRuleNeedsLeftOrRightAlone()
    {
        var ram = new byte[ClassicMatch.StateSize];
        foreach (var (pad, expected) in new[] { (0, 0x22), (Left, 0x41), (Right, 0x41), (Up, 0x28), (Left | Up, 0x28), (B, 0x22) })
        {
            ram[0x1D] = (byte)pad;
            Assert.Equal(expected, T358Skills.LandingRule(ram, 0x41));
            Assert.Equal(0x22, T358Skills.LandingRule(ram, 0x22));
        }
    }

    // A fresh movement <movement> for object 0 (running, the skill bits <skills>): the movement after one handler run.
    private static int Handler(ClassicPrgRom rom, ClassicStepState state, int movement, byte skills, byte objState)
    {
        byte[] ram = Ram(0, skills, objState);
        ram[0x459] = (byte)movement;
        ram[0x4B0] = 0xFF;
        using (ClassicStepState.Enter(state)) ClassicAirMovement.RunHandler(ram, 0, rom);
        return ram[0x459];
    }

    /// <summary>Developer: the drill works in several ways: $31 (loose ball) -> $4A and $42 (a running jump at the carrier's side)
    /// -> $4E are both kept in T358; the original's $3B -> $50 is gone.</summary>
    [SkippableFact]
    public void DrillHandlersReplaceTheMovement()
    {
        ClassicPrgRom rom = Rom();
        ClassicStepState hack = State(SkillRule.Hack);
        Assert.Equal(0x4A, Handler(rom, hack, 0x31, 0x08, 0x88));
        Assert.Equal(0x4E, Handler(rom, hack, 0x42, 0x08, 0x88));
        Assert.Equal(0x50, Handler(rom, State(null), 0x3B, 0x08, 0x88));
        Assert.NotEqual(0x50, Handler(rom, hack, 0x3B, 0x08, 0x88) & 0x7F);
        Assert.Equal(0xB1, Handler(rom, hack, 0x31, 0x00, 0x88));                 // no bit: the plain $31 runs
    }

    /// <summary>T358 8A40: no team facing (A00C) on the krutyshka's first frame; LandOnTeammate (9EBF) before it.</summary>
    [SkippableFact]
    public void KrutyshkaHandlerKeepsTheFacing()
    {
        ClassicPrgRom rom = Rom();
        byte[] Jumper() { byte[] r = Ram(0, 0x02, 0x88); r[0x459] = 0x5B; r[0x4A3] = 0x80; r[0x4B0] = 0xFF; r[0x4D6] = 3; r[0x5C] = 0x40; return r; }
        byte[] original = Jumper(), hack = Jumper();
        ClassicAirMovement.RunHandler(original, 0, rom);
        using (ClassicStepState.Enter(State(SkillRule.Hack))) ClassicAirMovement.RunHandler(hack, 0, rom);
        Assert.Equal(0xDB, hack[0x459]);
        Assert.Equal(0x80, hack[0x4A3]);
        Assert.NotEqual(original[0x4A3], hack[0x4A3]);
    }

    // The contact hook $7390 for ball 12 and candidate <y>.
    private static (bool Contact, int P30, int P2E) Contact(T358Skills skills, int y, int movement, byte facing, byte mode = 0)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x43] = 12; ram[0x44] = (byte)y;
        ram[0x459 + y] = (byte)movement;
        ram[0x4A3 + y] = facing;
        ram[0x57] = mode;
        ram[0x2E] = 0xAB; ram[0x2F] = 0xB5; ram[0x30] = 0xAB; ram[0x31] = 0xB6;
        bool contact = skills.Contact(ram);
        return (contact, ram[0x30] | ram[0x31] << 8, ram[0x2E] | ram[0x2F] << 8);
    }

    [Fact]
    public void SpinnerSkipsTheContactThenWidensTheHitbox()
    {
        var s = new T358Skills { Spinner = 1 };
        Assert.Equal((false, 0xB6AB, 0xB5AB), Contact(s, 10, 0xDC, 0x80));         // $0785 set: no contact
        Assert.Equal((true, 0xB6AB, 0xB5AB), Contact(s, 10, 0xD4, 0x80));          // not $5C: untouched
        Assert.Equal((true, 0xB6AB, 0xB5AB), Contact(s, 3, 0xDC, 0x80));           // not a keeper
        s.Spinner = 0;
        Assert.Equal((true, 0x73F8, 0xB5AB), Contact(s, 10, 0xDC, 0x80));          // side 0 facing $80: $30 first
        Assert.Equal((true, 0xB6AB, 0xB5AB), Contact(s, 10, 0xDC, 0x00));
        Assert.Equal((true, 0x73F8, 0xB5AB), Contact(s, 11, 0xDC, 0x00));          // side 1 facing $00
        Assert.Equal((true, 0xB6AB, 0xB5AB), Contact(s, 10, 0xDC, 0x80, mode: 0x20));   // `$57` bit 5: side 1 for both
        Assert.True(T358Skills.HitboxByte(0x73F8 + 3, out byte b) && b == 0x20);
        Assert.False(T358Skills.HitboxByte(0x73FD, out _));
    }

    [Fact]
    public void JuggleUsesTheCapturedOwnerAndFirstPendingPad()
    {
        var ram = new byte[ClassicMatch.StateSize];
        const int owner = 6;
        ram[0x4D6] = 1; // A new contact has already changed the last owner.
        ram[0x52A] = 0x80;
        ram[0x459 + owner] = 1;
        ram[0x569] = ram[0x56B] = owner;
        ram[0x574 + 3] = 0x20;
        Assert.False(T358Skills.FinishingJuggle(ram, owner));
        ram[0x574 + 1] = 0x40;
        ram[0x578 + 1] = T358Skills.PairWindow - 1;
        Assert.True(T358Skills.FinishingJuggle(ram, owner));
        ram[0x578 + 1]++;
        Assert.False(T358Skills.FinishingJuggle(ram, owner));
        ram[0x569] = 0xFF;
        Assert.True(T358Skills.FinishingJuggle(ram, owner));
    }

    [Fact]
    public void BufferedKickWaitsForTheFallingBallAtReachHeight()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var skills = new T358Skills();
        ram[0x465] = 0x8A;
        ram[0x4D6] = 4;
        ram[0x570 + 2] = 0x24;
        ram[0x392] = T358Skills.ReachHeight;
        ram[0x3A5] = 1;
        ram[0x43A] = 0x80;
        skills.FollowUp(ram, 2, 4);
        Assert.Equal(4, ram[0x570 + 2]);
        ram[0x3A5] = 0;
        ram[0x43A] = 0x7F;
        skills.FollowUp(ram, 2, 4);
        Assert.Equal(4, ram[0x570 + 2]);
        ram[0x43A] = 0x80;
        skills.FollowUp(ram, 2, 4);
        Assert.Equal(0x24, ram[0x570 + 2]);
    }
}
