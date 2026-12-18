using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Synthetic tests: no ROM required.</summary>
public class ClassicPadInputTests
{
    private static ClassicPrgRom SyntheticRom(byte pairWindow = 2, byte repeatWindow = 6)
    {
        byte[] prg = new byte[ClassicPrgRom.Size];
        prg[ClassicRomAddress.Source(7, 0xFBA9).PrgOffset] = pairWindow;
        prg[ClassicRomAddress.Source(7, 0xFBAA).PrgOffset] = repeatWindow;
        return new ClassicPrgRom(prg);
    }

    [Theory]
    [InlineData(0x80, 0x00, 0x80)] // pad not assigned
    [InlineData(0x02, 0x80, 0x80)] // object has bit 7 set in $0650
    [InlineData(0x02, 0x00, 0x05)] // current action not negative
    public void FailedGateOnlyRecordsPadIndex(byte assignment, byte control, byte action)
    {
        byte[] ram = new byte[0x800];
        Array.Fill(ram, (byte)0x33);
        ram[0x568 + 1] = assignment;
        ram[0x650 + 2] = control;
        ram[0x479 + 2] = action;
        byte[] before = (byte[])ram.Clone();

        ClassicPadRouter.Route(ram, 1, SyntheticRom());

        before[0x43] = 1;
        Assert.Equal(before, ram);
    }

    [Fact]
    public void SecondAbButtonWithinWindowProducesCombinedPress()
    {
        ClassicPrgRom rom = SyntheticRom();
        byte[] ram = new byte[0x800];

        // Frame 1: only the button that LSR maps to bit 6 is held (hold = $80 -> $40).
        ram[0x04] = 0x80;
        ClassicPadGestures.Update(ram, 0, rom);
        Assert.Equal(0x40, ram[0x574]);   // waiting for a partner
        Assert.Equal(0, ram[0x570]);

        // Frame 2: both held (hold = $C0 -> $60, shifted check sets bit 7).
        ram[0x04] = 0xC0;
        ClassicPadGestures.Update(ram, 0, rom);
        Assert.Equal(0xE0, ram[0x56C]);
        Assert.Equal(0xE0, ram[0x570]);   // rising edge of the combined state
    }

    [Fact]
    public void RepeatedDirectionWithinWindowIsReported()
    {
        ClassicPrgRom rom = SyntheticRom();
        byte[] ram = new byte[0x800];

        ram[0x08] = 0x01;                  // press right
        ClassicPadGestures.Update(ram, 0, rom);
        Assert.Equal(0x01, ram[0x580] & 0x0F);
        Assert.Equal(0, ram[0x57C]);

        ram[0x08] = 0;
        for (int i = 0; i < 3; i++) ClassicPadGestures.Update(ram, 0, rom);
        Assert.Equal(3, ram[0x584]);

        ram[0x08] = 0x01;                  // press again within 6 frames
        ClassicPadGestures.Update(ram, 0, rom);
        Assert.Equal(0x01, ram[0x57C]);
    }

    [Fact]
    public void RejectsWrongPadAndRamSize()
    {
        ClassicPrgRom rom = SyntheticRom();
        Assert.Throws<ArgumentOutOfRangeException>(() => ClassicPadRouter.Route(new byte[0x800], 4, rom));
        Assert.Throws<ArgumentException>(() => ClassicPadGestures.Update(new byte[0x10], 0, rom));
    }
}

/// <summary>Differential tests against 07:FAEE and 04:B4C9; skipped without the local ROM.</summary>
public class ClassicPadInputRomTests
{
    private readonly ITestOutputHelper _output;
    public ClassicPadInputRomTests(ITestOutputHelper output) => _output = output;

    private static (SubroutineRunner Runner, ClassicPrgRom Prg) Setup()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return (new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 20_000 },
                new ClassicPrgRom(LocalAssets.Rom!.Prg));
    }

    private static byte Pick(Random random, params byte[] values) => values[random.Next(values.Length)];

    [SkippableFact]
    public void GesturesMatchRomOnBiasedRandomState()
    {
        var (runner, prg) = Setup();
        var random = new Random(0xFAEE);
        byte[] initial = new byte[0x800];
        const int perPad = 25_000;
        for (int pad = 0; pad < 4; pad++)
        for (int i = 0; i < perPad; i++)
        {
            random.NextBytes(initial);
            if (random.Next(2) == 0) initial[0x04 + pad] &= 0xC0;                 // focus on A/B bits
            if (random.Next(2) == 0) initial[0x08 + pad] &= 0x0F;                 // focus on directions
            initial[0x574 + pad] = Pick(random, 0, 0x20, 0x40, 0x60, initial[0x574 + pad]);
            initial[0x578 + pad] = Pick(random, 0, 1, 2, 3, initial[0x578 + pad]);
            initial[0x584 + pad] = Pick(random, 0, 5, 6, 7, 0x7F, 0x80, initial[0x584 + pad]);

            byte[] expected = (byte[])initial.Clone();
            byte[] actual = (byte[])initial.Clone();
            SubroutineResult result = runner.Call(0xFAEE, expected, new CpuRegisters(0, (byte)pad, 0), 0, 8, 9);
            ClassicPadGestures.Update(actual, pad, prg);

            Assert.False(result.UnknownRead);
            Assert.Equal(pad, result.Registers.X);
            AssertRamEqual(expected, actual, $"FAEE pad={pad} case={i}");
        }

        _output.WriteLine($"07:FAEE: {4 * perPad} calls matched all non-stack RAM bytes.");
    }

    /// <summary>E25.h: in a match with rules a keeper's dive takes the angle of up/down held; everything else is the ROM's port.</summary>
    [SkippableFact]
    public void KeeperDiveFollowsUpDownWithRules()
    {
        var (_, prg) = Setup();
        var random = new Random(0x8A27);
        var c = new Kunio.Game.Core.Flow.MatchConfig(1, 1);
        var state = new ClassicStepState { Rules = new Kunio.Game.Core.Flow.MatchRules(c.HalfSeconds, c.Overtime, c.OvertimeSeconds, c.Penalties,
            skillRule: Kunio.Game.Core.Flow.SkillRule.Original) };
        byte[] initial = new byte[0x800];
        int dives = 0;
        for (int i = 0; i < 40_000; i++)
        {
            random.NextBytes(initial);
            int pad = random.Next(4);
            byte obj = (byte)random.Next(0x0A, 0x0C);
            initial[0x568 + pad] = obj;
            initial[0x650 + obj] &= 0x7F;
            initial[0x479 + obj] |= 0x80;
            byte[] classic = (byte[])initial.Clone(), rules = (byte[])initial.Clone();
            try { ClassicPadRouter.Route(classic, pad, prg); }
            catch (Exception e) when (e is ClassicRomHangException or NotSupportedException) { continue; }
            using (ClassicStepState.Enter(state)) ClassicPadRouter.Route(rules, pad, prg);
            bool dive = ClassicPadRouter.IsDive(classic[0x479 + obj]) && classic[0x479 + obj] != initial[0x479 + obj] && (classic[0x1D] & 0x0C) != 0;
            if (dive)
            {
                dives++;
                Assert.Equal((classic[0x1D] & 0x08) != 0 ? 0x00 : 0x80, rules[0x4B0 + obj]);
                rules[0x4B0 + obj] = classic[0x4B0 + obj];
            }
            Assert.Equal(classic, rules);
        }
        _output.WriteLine($"{dives} dives with up/down held");
        Assert.True(dives > 50, $"only {dives} dives");
    }

    /// <summary>E32.c: with the T358 skills the router's rule store is the hack's JMP $BD25: $BD45 (the jump volley flag and
    /// action), then the angle from the d-pad (B712), then E25.h's dive angle; everything else as the ROM. E32.d: rule 8 = $07 with
    /// up/down becomes the drill $31 on screen ($D9+X, T358's `$7A40`) or $11 off it (08:$8820), every $31 off screen $11 ($BD2B).
    /// The landing rule $0B (movement $02, T358's table and $7400) is left to <c>T358SkillsTests</c>.</summary>
    [SkippableFact]
    public void T358SkillsRouterHookAgainstRom()
    {
        var (_, prg) = Setup();
        var random = new Random(0xBD25);
        var state = new ClassicStepState { Rules = new Kunio.Game.Core.Flow.MatchRules(new Kunio.Game.Core.Flow.MatchConfig(1, 1)) };
        byte[] initial = new byte[0x800];
        int rules = 0, flags = 0, drills = 0, off = 0;
        for (int i = 0; i < 8_000; i++)
        {
            random.NextBytes(initial);
            int pad = random.Next(4);
            byte obj = (byte)random.Next(0x0C);
            initial[0x568 + pad] = obj;
            initial[0x650 + obj] &= 0x7F;
            initial[0x479 + obj] |= 0x80;
            if (random.Next(2) == 0) initial[0x486 + obj] |= 0x80;
            if (random.Next(2) == 0) initial[0x04 + pad] = (byte)(initial[0x04 + pad] & 0xF0 | random.Next(1, 3));   // left or right alone
            else if (random.Next(2) == 0) initial[0x04 + pad] = (byte)(initial[0x04 + pad] & 0xF0 | random.Next(1, 3) << 2);   // up or down
            if ((initial[0x459 + obj] & 0x7F) == 0x02) initial[0x459 + obj] ^= 0x01;
            initial[0xD9 + obj] = (byte)random.Next(2);                                                         // on screen or not
            initial[0x578 + pad] = (byte)random.Next(3, 0xFF);           // E32.g: a partner wait the 2- and 4-frame windows end alike
            if ((initial[0x459 + 12] & 0x7F) == 0x0A) initial[0x459 + 12] ^= 0x01;                               // and no lift to buffer for
            byte[] classic = (byte[])initial.Clone(), hack = (byte[])initial.Clone();
            try { ClassicPadRouter.Route(classic, pad, prg); }
            catch (Exception e) when (e is ClassicRomHangException or NotSupportedException) { continue; }
            state.Skills.Clear();
            using (ClassicStepState.Enter(state)) ClassicPadRouter.Route(hack, pad, prg);
            byte angle = prg.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xB727 + (classic[0x1D] & 0x0F))));
            bool rule = classic[0x479 + obj] != initial[0x479 + obj] && classic[0x4B0 + obj] == initial[0x4B0 + obj];
            if (classic[0x479 + obj] != initial[0x479 + obj] && classic[0x4B0 + obj] == initial[0x4B0 + obj] && initial[0x4B0 + obj] == angle) continue;   // rule or fixed?
            var expected = new Kunio.Game.Core.Flow.T358Skills();
            if (rule)
            {
                rules++;
                int a = classic[0x479 + obj];
                if (a == 0x07 && (classic[0x1D] & 0x0C) != 0) { a = classic[0xD9 + obj] != 0 ? 0x31 : 0x11; drills++; }
                if (a == 0x31 && classic[0xD9 + obj] == 0) { a = 0x11; off++; }
                classic[0x479 + obj] = (byte)a;
                expected.Gate(classic, obj);
                classic[0x4B0 + obj] = angle;
                if (obj >= 0x0A && ClassicPadRouter.IsDive(classic[0x479 + obj]) && (classic[0x1D] & 0x0C) != 0)
                    classic[0x4B0 + obj] = prg.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xB727 + (classic[0x1D] & 0x0C))));
            }
            if (expected.Volley(obj)) flags++;
            Assert.Equal(expected.Volley(obj), state.Skills.Volley(obj));
            Assert.Equal(classic, hack);
        }
        _output.WriteLine($"{rules} rule actions, {flags} jump volley flags, {drills} drills from rule 8, {off} off screen");
        Assert.True(rules > 1000 && drills > 0 && off > 0, $"only {rules} rule actions, {flags} flags, {drills} drills, {off} off screen");
    }

    [SkippableFact]
    public void RouterMatchesRomOnBiasedRandomState()
    {
        var (runner, prg) = Setup();
        var random = new Random(0xB4C9);
        byte[] initial = new byte[0x800];
        var outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        const int perPad = 25_000;

        for (int pad = 0; pad < 4; pad++)
        for (int i = 0; i < perPad; i++)
        {
            random.NextBytes(initial);
            int roll = random.Next(10);
            byte obj = roll < 7 ? (byte)random.Next(0x0C) : roll < 8 ? (byte)random.Next(0x0C, 0x13)
                     : (byte)random.Next(0x80);
            initial[0x568 + pad] = roll == 9 && random.Next(2) == 0 ? (byte)(0x80 | obj) : obj;
            if (random.Next(10) < 8) initial[0x650 + obj] &= 0x7F;
            if (random.Next(10) < 8) initial[0x479 + obj] |= 0x80;
            if (random.Next(2) == 0) initial[0x4D6] = obj;
            if (random.Next(3) == 0) initial[0x465] = Pick(random, 0x0A, 0x8A);
            if (random.Next(3) == 0) initial[0x459 + obj] = Pick(random, 0x02, 0x03, 0x58, 0xD8);
            if (random.Next(3) == 0) initial[0x4BD + obj] = 0;

            byte[] expected = (byte[])initial.Clone();
            byte[] actual = (byte[])initial.Clone();
            string context = $"B4C9 pad={pad} case={i}";

            SubroutineResult? result = null;
            bool romHung = false;
            try
            {
                result = runner.Call(0xB4C9, expected, new CpuRegisters(0, (byte)pad, 0), 0, 8, 9);
            }
            catch (InvalidOperationException)
            {
                romHung = true; // instruction limit: endless loop in the original
            }

            if (romHung)
            {
                Assert.Throws<ClassicRomHangException>(() => ClassicPadRouter.Route(actual, pad, prg));
                Count(outcomes, "hang (04:B5EB loop)");
                continue;
            }

            if (result!.UnknownRead)
            {
                Assert.Throws<NotSupportedException>(() => ClassicPadRouter.Route(actual, pad, prg));
                Count(outcomes, "unmodelled read");
                continue;
            }

            ClassicPadRouter.Route(actual, pad, prg);
            Assert.Equal(pad, result.Registers.X);
            AssertRamEqual(expected, actual, context);
            Count(outcomes, Classify(initial, expected, pad));
        }

        foreach (var (name, count) in outcomes) _output.WriteLine($"{name}: {count}");
        _output.WriteLine($"04:B4C9: {4 * perPad} calls compared.");
    }

    /// <summary>
    /// The endless loop at 04:B5EB needs state bit 7 clear and rule byte 0 negative.
    /// State class 1 is the only class reached with bit 7 set; every other class
    /// table must therefore have a non-negative byte 0 for the loop to be unreachable.
    /// </summary>
    [SkippableFact]
    public void EndlessLoopIsUnreachableWithRomRuleTables()
    {
        var (_, prg) = Setup();
        int Word(int cpu) => prg.ReadWord(ClassicRomAddress.Source(4, (ushort)cpu));
        int Byte(int cpu) => prg.ReadByte(ClassicRomAddress.Source(4, (ushort)cpu));

        for (int state = 0; state < 256; state++)
        {
            int cls = 0;
            if ((state & 0xB0) != 0) { cls++; if ((state & 0x80) == 0) { cls++; if ((state & 0x20) == 0) cls++; } }
            Assert.Equal(cls == 1, (state & 0x80) != 0);
        }

        int negativeClassOneTables = 0;
        for (int context = 0; context < 6; context++)
        for (int cls = 0; cls < 4; cls++)
        {
            int rules = Word(Word(0xB737 + (context * 2)) + (cls * 2));
            bool negative = (Byte(rules) & 0x80) != 0;
            if (cls == 1) negativeClassOneTables += negative ? 1 : 0;
            else Assert.False(negative, $"context {context} class {cls}: rule byte 0 is negative");
        }

        _output.WriteLine($"Rule byte 0 is negative only in class-1 tables ({negativeClassOneTables} of 6): loop unreachable.");
    }

    private static string Classify(byte[] before, byte[] after, int pad)
    {
        int obj = before[0x568 + pad];
        if ((obj & 0x80) != 0 || (before[0x650 + obj] & 0x80) != 0 || (before[0x479 + obj] & 0x80) == 0)
            return "gate closed";
        bool angle = before[0x4B0 + obj] != after[0x4B0 + obj];
        bool actionChanged = before[0x479 + obj] != after[0x479 + obj];
        string role = obj < 0x0A ? "field" : obj < 0x0C ? "keeper" : "other";
        return actionChanged ? $"{role}: action ${after[0x479 + obj]:X2}" : $"{role}: no action{(angle ? ", angle" : "")}";
    }

    private static void Count(IDictionary<string, int> map, string key) =>
        map[key] = map.TryGetValue(key, out int n) ? n + 1 : 1;

    private static void AssertRamEqual(byte[] expected, byte[] actual, string context)
    {
        for (int address = 0; address < 0x800; address++)
        {
            if (address is >= 0x100 and < 0x200) continue; // oracle JSR/RTS sentinel stack
            if (expected[address] != actual[address])
                Assert.Fail($"{context}, RAM ${address:X4}: ROM={expected[address]:X2}, Core={actual[address]:X2}");
        }
    }
}
