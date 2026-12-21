using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Bank-03 AI routines against the ROM (bank 03 mapped at $8000, R6=6, R7=7).</summary>
public class ClassicAiTests(ITestOutputHelper output)
{
    private const int Cases = 12000;

    [SkippableTheory]
    [InlineData(0x102, -32)] // first page-one address with Y = 3n
    [InlineData(0x12C, 32)]  // Y = $FF
    [InlineData(0x02F, -1)]  // Y wraps to 2
    [InlineData(0x100, 0)]   // reached after a wrap
    public void BlockingSideScansPageOneLikeTheRom(int target, int delta)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var ram = new byte[0x800];
        ram[0x4B0 + 5] = 0x80;
        ram[target] = (byte)(0x80 + delta);
        var expected = (byte[])ram.Clone();
        var result = new SubroutineRunner(LocalAssets.Rom!).Call(0x9ABA, expected, new CpuRegisters(0, 5, 0), 0, 6, 7);
        Assert.False(result.UnknownRead);
        ClassicAiOrders.BlockingSide(ram, 5);
        Assert.Equal(unchecked((byte)delta), ram[0x1E]);
        Assert.Equal(delta < 0 ? 255 : 0, ram[0x2A]);
        ClassicActionMotionTests.AssertRam(expected, ram, $"03:9ABA target {target:X4}");
    }

    [Fact]
    public void BlockingSideStopsIfTheRomWouldRepeatForever()
    {
        var ram = new byte[0x800];
        ram[0x4B0] = 0x80;
        Assert.Throws<NotSupportedException>(() => ClassicAiOrders.BlockingSide(ram, 0));
    }

    [SkippableTheory]
    [InlineData((ushort)0xF469)]
    [InlineData((ushort)0xF564)]
    [InlineData((ushort)0xFA6D)]
    [InlineData((ushort)0xF9DE)]
    public void FixedBankAiMathMatchesRom(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            byte x = (byte)random.Next(13), y = (byte)random.Next(13);
            if (i % 3 == 0) { ram[0x327 + x] = (byte)random.Next(4); ram[0x327 + y] = ram[0x327 + x]; ram[0x360 + x] = ram[0x360 + y] = 0; }
            if (i % 5 == 0) { ram[0x2C] = ram[0x2D] = 0; }
            if (i % 7 == 0) { ram[0x2E] = ram[0x2F] = 0; }
            if (i % 4 == 0) { ram[0x2D] = 0; ram[0x2F] = 0; }
            if (entry == 0xF9DE)
            {
                ram[0x27] = (byte)(1 + random.Next(6)); ram[0x22] = x;
                ram[0x23] = (byte)random.Next(12); ram[0x29] = (byte)(1 + random.Next(2)); ram[0x28] = (byte)random.Next(ram[0x23], 13);
                for (int o = 0; o < 13; o++) { ram[0x327 + o] = (byte)random.Next(3); ram[0x360 + o] = 0; }
            }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, x, y), 0, 6, 7);
            Assert.False(result.UnknownRead);
            switch (entry)
            {
                case 0xF469: ClassicAiMath.Divide16(actual); break;
                case 0xF564:
                    bool overflow = ClassicAiMath.Multiply16(actual);
                    Assert.Equal((result.Registers.P & 1) != 0, overflow);
                    break;
                case 0xFA6D: Assert.Equal(result.Registers.A, ClassicAiMath.Distance(actual, x, y)); break;
                default: ClassicAiMath.Nearest(actual); break;
            }
            ClassicActionMotionTests.AssertRam(expected, actual, $"07:{entry:X4} case {i}");
        }
        output.WriteLine($"07:{entry:X4}: {Cases} ROM calls match.");
    }

    /// <summary>Runs a Core port; returns A, Y and carry where the original's callers use them, else null.</summary>
    internal static (int? A, int? Y, bool? C) RunTeam(ushort entry, byte[] ram, byte x, byte y, ClassicPrgRom prg)
    {
        switch (entry)
        {
            case 0x8194: ClassicAiTeam.SetBallPosition(ram); return (null, null, null);
            case 0x826B: return (null, ClassicAiTeam.AssignByRole(ram, y), null);
            case 0x9B4C: return (null, ClassicAiTeam.TopBits(ram, x), null);
            case 0xA520: return (ClassicAiTeam.VelocityDirection(ram, y), null, null);
            case 0xB12D: ClassicAiTeam.ApplyFormationRoles(ram, y, prg); return (null, null, null);
            case 0x821F: return (null, ClassicAiTeam.MarkFirstFree(ram), null);
            case 0xB0D7: return (ClassicAiTeam.FieldBand(ram, y), null, null);
            case 0x8F70: return (ClassicAiTeam.MaskTest(ram, x), null, null);
            case 0x8F8F: return (ClassicAiTeam.RoomForSkill(ram, x), null, null);
            case 0x9AE4: ClassicAiTeam.BendMask(ram, x); return (null, null, null);
            case 0x9E3D: ClassicAiTeam.PadToKeeperControl(ram, x, prg); return (null, null, null);
            case 0xA0D7: return (ClassicAiTeam.OpponentHasBall(ram, x), null, null);
            case 0x9E4A: ClassicAiTeam.PassSkill(ram, x, prg); return (null, null, null);
            case 0xA301: return (null, null, ClassicAiTeam.ShotChance(ram, x, y, prg));
            case 0xA4A8: ClassicAiTeam.ChooseSupportOrder(ram, x, prg); return (null, null, null);
            case 0xAF38: return (ClassicAiTeam.DirectionBetween(ram, x, y, prg), null, null);
            case 0xB034: ClassicAiTeam.FindInWindow(ram, x, y, prg); return (null, null, null);
            case 0xB0AE: ClassicAiTeam.KeeperZones(ram); return (null, null, null);
            case 0x98D0: ClassicAiTeam.PredictPosition(ram, y); return (null, null, null);
            case 0x9B75: ClassicAiTeam.HandicapTarget(ram, x); return (null, null, null);
            case 0xAE4B: ClassicAiTeam.TargetOffset(ram, x); return (null, null, null);
            case 0xB175: ClassicAiTeam.SteerToward(ram, x, prg); return (null, null, null);
            case 0x985F: ClassicAiTeam.ChaseAction(ram, x, prg); return (null, null, null);
            case 0x99B5: ClassicAiTeam.ChaseObject(ram, x, y, prg); return (null, null, null);
            case 0x99F4: ClassicAiTeam.ObstacleMasks(ram, x, prg); return (null, null, null);
            case 0xAE37: ClassicAiTeam.SlotOffset(ram, x); return (null, null, null);
            case 0xAEBF: return (null, null, ClassicAiTeam.MovingAway(ram, x, y));
            case 0x9F31: ClassicAiTeam.AdjustNibble(ram, y); return (null, null, null);
            case 0x9E94: ClassicAiTeam.TeamCue(ram, x, prg); return (null, null, null);
            case 0x9F02: ClassicAiTeam.TargetCue(ram, x, true, prg); return (null, null, null);
            case 0x9F09: ClassicAiTeam.TargetCue(ram, x, false, prg); return (null, null, null);
            case 0x9D86: ClassicAiTeam.ReceiversForFreeBall(ram, x); return (null, null, null);
            case 0x9E03: ClassicAiTeam.ReceiversForOwner(ram, x); return (null, null, null);
            case 0x9CB4: ClassicAiTeam.TeamRequest(ram, x, prg); return (null, null, null);
            case 0x9BE4: ClassicAiTeam.TeamPassTarget(ram, x, prg); return (null, null, null);
            case 0x9BD2: ClassicAiTeam.PassTargets(ram, prg); return (null, null, null);
            case 0xA0EC: return (ClassicAiTeam.TargetOwnsBall(ram, x), null, null);
            case 0xA022: ClassicAiTeam.ExecuteRequest(ram, x, prg); return (null, null, null);
            case 0xA017: ClassicAiTeam.ExecuteRequests(ram, prg); return (null, null, null);
            case 0xA7A1: ClassicAiTeam.CueText(ram, prg); return (null, null, null);
﻿            case 0x8261: return (null, ClassicAiTeam.FillOrders(ram, y, 0), null);
            case 0xA2E6: return (ClassicAiTeam.ScoreLead(ram, x), null, null);
            case 0xA106: ClassicAiTeam.AttackOrders(ram, x, prg); return (null, null, null);
            case 0xA39C: ClassicAiTeam.DefenceOrders(ram, x, prg); return (null, null, null);
            case 0xA59B: ClassicAiTeam.LooseBallOrders(ram, x, prg); return (null, null, null);
            case 0x81A9: ClassicAiTeam.TeamOrders(ram, prg); return (null, null, null);
            default: throw new ArgumentOutOfRangeException(nameof(entry));
        }
    }

    public static IEnumerable<object[]> TeamEntries() => new ushort[]
        { 0x8194, 0x826B, 0x9B4C, 0xA520, 0xB12D, 0x821F, 0xB0D7, 0x8F70, 0x8F8F, 0x9AE4, 0x9E3D, 0xA0D7, 0x9E4A,
          0xA301, 0xA4A8, 0xAF38, 0xB034, 0xB0AE ,
          0x98D0, 0x9B75, 0xAE4B, 0xB175, 0x985F, 0x99B5 ,
          0x99F4, 0xAE37, 0xAEBF ,
          0x9F31, 0x9E94, 0x9F02, 0x9F09, 0x9D86, 0x9E03, 0x9CB4, 0x9BE4, 0x9BD2 ,
          0xA0EC, 0xA022, 0xA017, 0xA7A1 ,
          0x8261, 0xA2E6, 0xA106 ,
          0xA39C, 0xA59B ,
          0x81A9 }
        .Select(e => new object[] { e });

    [SkippableTheory]
    [MemberData(nameof(TeamEntries))]
    public void TeamAiRoutinesMatchRom(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = TeamState(random, i);
            if (entry == 0x9CB4) ram[0x1C] = (byte)(i % 4); // callers pass requests 0..3
            if (entry is 0xA022 or 0xA017) { ram[0x678] = (byte)(i % 5 == 4 ? 0xFF : i % 4); ram[0x679] = (byte)((i / 5) % 4); }
            if (entry == 0xA7A1 && i % 2 == 0) ram[0x59] = 2;
            byte x = (byte)(entry is 0x9E3D or 0x9E4A or 0xA301 or 0x9E94 or 0x9F02 or 0x9F09 or 0x9D86 or 0x9E03 or 0x9CB4 or 0x9BE4 or 0xA0EC or 0xA022 or 0xA2E6 or 0xA106 or 0xA39C or 0xA59B ? i % 2 : i % 12), y = (byte)(entry is 0x826B or 0xB034 or 0x8261 ? i % 2 : i % 13);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, x, y), 0, 6, 7);
            Assert.False(result.UnknownRead);
            var (a, ry, c) = RunTeam(entry, actual, x, y, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"03:{entry:X4} case {i}");
            if (a is int av) Assert.True(result.Registers.A == av, $"03:{entry:X4} case {i}: A ROM={result.Registers.A:X2} Core={av:X2}");
            if (c is bool cv) Assert.True(((result.Registers.P & 1) != 0) == cv, $"03:{entry:X4} case {i}: carry differs");
            if (ry is int yv) Assert.True(result.Registers.Y == yv, $"03:{entry:X4} case {i}: Y ROM={result.Registers.Y:X2} Core={yv:X2}");
        }
        output.WriteLine($"03:{entry:X4}: {Cases} ROM calls match (RAM and used registers).");
    }

    /// <summary>03:A59B with every outfield player of the team in a movement that 03:821F skips: the last list entry is stale
    /// scratch, often not an object (a match of random pads reached this, E13.b).</summary>
    [SkippableFact]
    public void LooseBallOrdersWithNoFreePlayerMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xE13B);
        int outside = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = TeamState(random, i);
            byte x = (byte)(i % 2);
            for (int o = x; o < 12; o += 2) ram[0x459 + o] = 0x2D;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xA59B, expected, new CpuRegisters(0, x, 0), 0, 6, 7);
            Assert.False(result.UnknownRead);
            ClassicAiTeam.LooseBallOrders(actual, x, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"case {i}");
            if (Enumerable.Range(0x674, 0x78).Any(a => expected[a] != ram[a])) outside++;
        }
        output.WriteLine($"{Cases} ROM calls match; bytes above the orders changed in {outside}.");
    }

    /// <summary>Random RAM biased toward match-like positions, owners and movements.</summary>
    internal static byte[] TeamState(Random random, int i)
    {
        byte[] ram = new byte[0x800]; random.NextBytes(ram);
        for (int o = 0; o < 13; o++)
        {
            if (i % 3 != 0) { ram[0x327 + o] = (byte)random.Next(4); ram[0x360 + o] = (byte)random.Next(2); }
            if (i % 4 == 0) ram[0x3E8 + o] = ram[0x3F6 + o] = 0;
            if (i % 5 == 0) ram[0x404 + o] = ram[0x412 + o] = 0;
            ram[0x4CA + o] = (byte)random.Next(12);
        }
        ram[0x4D6] = (byte)random.Next(12);
        for (int k = 0; k < 12; k += 2) ram[0x2C + k] = (byte)random.Next(13);
        if (i % 2 == 0) for (int team = 0; team < 2; team++) ram[0x530 + team] = (byte)(random.Next(3) | random.Next(6) << 2 | (ram[0x530 + team] & 0xE0));
        if (i % 6 == 0) ram[0x57] &= 0xFC;
        return ram;
    }

    public static IEnumerable<object[]> OrderHandlers() => new (int Order, ushort Entry)[]
    {
        (0x00, 0x83B1), (0x01, 0x86C4), (0x02, 0x873F), (0x03, 0x8760), (0x04, 0x8734), (0x05, 0x83CA),
        (0x06, 0x85F7), (0x07, 0x84B9), (0x08, 0x84D1), (0x09, 0x8529), (0x0A, 0x8636),
        (0x0B, 0x8763), (0x0C, 0x87D1), (0x0D, 0x8858), (0x0E, 0x89DD), (0x0F, 0x8AC8), (0x10, 0x8FAB), (0x11, 0x8FBB),
        (0x14, 0x903E), (0x15, 0x90B7), (0x16, 0x90CC), (0x17, 0x90F1), (0x1A, 0x90F7), (0x1B, 0x9106), (0x1D, 0x912F),
        (0x23, 0x920B), (0x20, 0x9158), (0x21, 0x84B9), (0x22, 0x9158), (0x24, 0x92EC),
        (0x25, 0x9376), (0x26, 0x9493), (0x27, 0x94A5), (0x28, 0x9533), (0x29, 0x962F), (0x2A, 0x969D), (0x2B, 0x972D),
    }.Select(p => new object[] { p.Order, p.Entry });

    [SkippableTheory]
    [MemberData(nameof(OrderHandlers))]
    public void OrderHandlersMatchRom(int order, ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry ^ order << 8);
        int rejected = 0;
        var reasons = new Dictionary<string, int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = TeamState(random, i);
            byte x = (byte)(order is 0x05 or 0x0D or 0x0E or 0x27 ? 0x0A + i % 2 : order == 0x22 ? 6 + i % 4 : i % 12);
            ram[0x65C + x] = (byte)order;
            if (order == 0x0B) ram[0x530 + (x & 1)] = (byte)(random.Next(3) | random.Next(6) << 2);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            try { ClassicAiOrders.Handler(actual, x, order, prg); }
            catch (NotSupportedException e) { rejected++; reasons[e.Message] = reasons.GetValueOrDefault(e.Message) + 1; continue; }
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, x, 0), 0, 6, 7);
            Assert.False(result.UnknownRead, $"order ${order:X2} case {i}");
            ClassicActionMotionTests.AssertRam(expected, actual, $"order ${order:X2} (03:{entry:X4}) case {i}");
        }
        Assert.True(rejected < Cases / 4, $"{rejected} cases rejected.");
        output.WriteLine($"order ${order:X2} at 03:{entry:X4}: {Cases - rejected} ROM calls match, {rejected} rejected.");
        foreach (var r in reasons) output.WriteLine($"  rejected {r.Value}: {r.Key}");
    }

    [SkippableFact]
    public void OrderDispatchAndMultiplyMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x8339);
        int[] supported = Enumerable.Range(0, 0x2C).Where(ClassicAiOrders.Supports).ToArray();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = TeamState(random, i);
            byte x = (byte)(i % 12);
            ram[0x65C + x] = (byte)supported[random.Next(supported.Length)];
            if (ram[0x65C + x] is 0x05 or 0x0D or 0x0E or 0x27) x = (byte)(0x0A + i % 2);
            ram[0x65C + x] = (byte)supported[random.Next(supported.Length)];
            if (ram[0x65C + x] == 0x22 && (x < 6 || x > 9)) ram[0x65C + x] = 0x20;
            ram[0x530 + (x & 1)] = (byte)(random.Next(3) | random.Next(6) << 2);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            Assert.False(runner.Call(0x8339, expected, new CpuRegisters(0, x, 0), 0, 6, 7).UnknownRead);
            ClassicAiOrders.Run(actual, x, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"03:8339 case {i}");

            byte[] m = TeamState(random, i), me = (byte[])m.Clone();
            SubroutineResult mr = runner.Call(0xF59B, me, new CpuRegisters(0, 0, 0), 0, 6, 7);
            Assert.Equal((mr.Registers.P & 1) != 0, ClassicAiMath.Multiply24By8(m));
            ClassicActionMotionTests.AssertRam(me, m, $"07:F59B case {i}");
        }
        output.WriteLine($"03:8339 and 07:F59B: {Cases} ROM calls each match.");
    }

    [SkippableFact]
    public void TeamStepMatchesRomWhenAllOrdersArePorted()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x8015);
        int matched = 0, unported = 0;
        var reasons = new Dictionary<string, int>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = TeamState(random, i);
            for (int team = 0; team < 2; team++)
            {
                ram[0x530 + team] = (byte)(random.Next(3) | random.Next(6) << 2);
                int request = random.Next(5);
                ram[0x678 + team] = request == 4 ? (byte)0xFF : (byte)request;
            }
            for (int p = 0; p < 12; p++) ram[0x65C + p] = (byte)random.Next(0x2C);
            if (i % 3 == 0) ram[0x59] = 2;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            try { ClassicAiTeam.TeamStep(actual, prg); }
            catch (NotSupportedException e) { unported++; reasons[e.Message] = reasons.GetValueOrDefault(e.Message) + 1; continue; }
            Assert.False(runner.Call(0x8015, expected, new CpuRegisters(0, 0, 0), 0, 6, 7).UnknownRead, $"case {i}");
            ClassicActionMotionTests.AssertRam(expected, actual, $"03:8015 case {i}");
            matched++;
        }
        Assert.True(matched > Cases / 20,$"Only {matched} team steps avoided unported orders.");
        output.WriteLine($"03:8015: {matched} complete team steps match ROM; {unported} were rejected (states outside the original tables).");
        foreach (var r in reasons.OrderByDescending(r => r.Value)) output.WriteLine($"  {r.Value}: {r.Key}");
    }

    [SkippableFact]
    public void PlayerCueMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB999);
        byte[] cued = { 0x09, 0x07, 0x31, 0x3A, 0x0A, 0x35, 0x22, 0x3B, 0x23, 0x42, 0x2D, 0x5A, 0x01, 0x20 };
        int written = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            byte x = (byte)(i % 12);
            ram[0x57] &= (byte)(i % 9 == 0 ? 0xFF : 0xDF);
            ram[0x459 + x] = i % 7 == 0 ? (byte)random.Next(256) : cued[random.Next(cued.Length)];
            int team = x & 1;
            if (i % 2 == 0) ram[0x568 + team] = x;
            if (i % 3 == 0) ram[0x67A + team] = (byte)((ram[0x67A + team] & 0xF0) | x);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB999, expected, new CpuRegisters(0, x, (byte)team), 0, 6, 7);
            Assert.False(result.UnknownRead);
            ClassicAi.PlayerCue(actual, x, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"03:B999 case {i}");
            if (expected[0x684 + team] == 0x20 && ram[0x684 + team] != 0x20) written++;
        }
        Assert.True(written > Cases / 20);
        output.WriteLine($"03:B999: {Cases} ROM calls match; {written} wrote a cue.");
    }
}
