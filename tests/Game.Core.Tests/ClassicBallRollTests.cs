using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Ball friction, rolling handlers 01/06/07, contact search B1D3 and response AD41 against the ROM.</summary>
public class ClassicBallRollTests(ITestOutputHelper output)
{
    private const int Cases = 12000;

    [SkippableFact]
    public void FrictionMatchesRomOnRandomRam()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x94D9);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            byte x = (byte)(i % 13), a = (byte)(i % 4 == 0 ? random.Next(256) : 0);
            if (i % 3 == 0) ram[0x13C] = (byte)(i % 4);
            if (i % 5 == 0) { ram[0x3F6 + x] = (byte)(i % 2 == 0 ? 0 : 0xFF); ram[0x412 + x] = (byte)(i % 4 < 2 ? 0 : 0xFF); }
            Compare(runner, prg, 0x94D9, ram, x, a, 0, $"friction case {i}");
        }
        output.WriteLine($"$94D9: {Cases} complete ROM calls match, including near-zero clamps.");
    }

    [SkippableFact]
    public void SoundInitializationMatchesRomForEveryOrdinaryId()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xC2E4);
        int calls = 0;
        for (int id = 1; id <= 0x50; id++)
        for (int i = 0; i < 200; i++, calls++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            if (i % 2 == 0) ram[0x58B] &= 0x3F;
            Compare(runner, prg, 0xC2E4, ram, (byte)(i % 13), (byte)id, 0, $"sound ${id:X2} case {i}");
        }
        output.WriteLine($"07:C2E4: {calls} ROM calls for table IDs $01..$50 match, including demo gating.");
    }

    [SkippableFact]
    public void SoundSilencePathMatchesRomForZeroAndCommandIds()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x8046);
        int calls = 0;
        var ids = new List<int> { 0 };
        for (int id = 0x80; id < 0xFB; id++) ids.Add(id);
        foreach (int id in ids)
        for (int i = 0; i < 100; i++, calls++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            if (i % 2 == 0) ram[0x58B] &= 0x3F;
            Compare(runner, prg, 0xC2E4, ram, (byte)(i % 13), (byte)id, 0, $"sound ${id:X2} case {i}");
        }
        output.WriteLine($"07:C2E4: {calls} ROM calls for the silence path (ID 0 and $80..$FA, 00:8046) match, including demo gating.");
    }

    [SkippableTheory]
    [InlineData((ushort)0xAD41)]
    [InlineData((ushort)0xB1D3)]
    [InlineData((ushort)0xB217)]
    [InlineData((ushort)0x8D6A)]
    [InlineData((ushort)0x9FE0)]
    [InlineData((ushort)0x8FEE)]
    [InlineData((ushort)0x8FC8)]
    [InlineData((ushort)0x8F7B)]
    [InlineData((ushort)0x8D43)]
    [InlineData((ushort)0x905F)]
    [InlineData((ushort)0x90DA)]
    [InlineData((ushort)0x9147)]
    [InlineData((ushort)0x935A)]
    [InlineData((ushort)0x938D)]
    [InlineData((ushort)0x8D55)]
    public void ContactAndRollingHandlersMatchRom(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        var categories = new int[9];
        int contacts = 0, ownerChanges = 0, unmodelled = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = ContactState(random, i, prg, out byte player);
            byte ballMovement = entry switch { 0x8FEE => 7, 0x8FC8 => 1, 0x8F7B => 6, 0x8D6A or 0xB217 => 3, 0x8D43 => 2, 0x905F => 8, 0x90DA => 9, 0x9147 => 0x14, 0x935A => 0x0C, 0x938D => 0x15, 0x8D55 => 0x13, _ => (byte)(3 + i % 0x15) };
            ram[0x465] = (byte)(ballMovement | (i % 3 == 0 ? 0 : 0x80));
            if (entry == 0xAD41)
            {
                int keeper = player >= 10 && ram[0x67C + player] < 0x80 ? 1 : 0;
                int category = prg.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xB097 + ((((ram[0x459 + player] << 1) & 0xFF) + keeper) & 0xFF))));
                categories[category >= 0x80 ? 8 : category]++;
            }
            byte before = ram[0x4D6];
            byte[]? after = Compare(runner, prg, entry, ram, 12, 0, player, $"${entry:X4} case {i}", out bool rejected);
            if (rejected || after is null) { unmodelled++; continue; }
            if (after[0x4D6] != before || after[0x465] != ram[0x465]) contacts++;
            if (after[0x4D6] != before) ownerChanges++;
        }
        if (entry is not (0x9FE0 or 0x8D43 or 0x8D55)) Assert.True(contacts > Cases / 100, $"Only {contacts} cases changed ball or owner state.");
        output.WriteLine($"${entry:X4}: {Cases} complete ROM calls match; {contacts} changed ball movement/owner, {ownerChanges} changed owner; {unmodelled} states read unmodelled hardware or stack bytes in ROM and were rejected by Core.");
        Assert.True(unmodelled < Cases / 100, $"{unmodelled} unmodelled states.");
        if (entry == 0xAD41)
        {
            for (int c = 0; c < 8; c++) Assert.True(categories[c] > 0 || c == 1, $"AD41 category {c} was not exercised.");
            output.WriteLine("AD41 categories 0..7 / none: " + string.Join(", ", categories));
        }
    }

    [SkippableFact]
    public void OwnerOffsetRoutineMatchesRomInBank04()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xAF94);
        int stack = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = ContactState(random, i, prg, out _);
            ram[0x94 + ram[0x4D6]] = (byte)(i % 5 == 0 ? random.Next(4) : 0);
            ram[0x46C + ram[0x4D6]] = (byte)(i % 3 == 0 ? random.Next(4) : 0);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xAF94, expected, new CpuRegisters(0, 12, 0), 0, 8, 9);
            Assert.False(result.UnknownRead);
            try { ClassicBallCarry.AttachToOwner(actual, 12, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page")) { stack++; continue; }
            ClassicActionMotionTests.AssertRam(expected, actual, $"04:AF94 case {i}");
        }
        Assert.True(stack < Cases / 20, $"{stack} states indexed into the stack page.");
        output.WriteLine($"04:AF94: {Cases - stack} ROM calls (bank 04 mapped) match; {stack} synthetic states indexed past the offset tables into the stack page and were rejected.");
    }

    private static byte[] Compare(SubroutineRunner runner, ClassicPrgRom prg, ushort entry, byte[] ram, byte x, byte a, byte y, string context)
        => Compare(runner, prg, entry, ram, x, a, y, context, out _)!;

    /// <summary>Returns null when the ROM read unmodelled hardware and Core rejected the same state.</summary>
    private static byte[]? Compare(SubroutineRunner runner, ClassicPrgRom prg, ushort entry, byte[] ram, byte x, byte a, byte y, string context, out bool rejected)
    {
        byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
        SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(a, x, y), 0, 12, 13);
        rejected = result.UnknownRead;
        if (rejected)
        {
            Assert.Throws<NotSupportedException>(() => ClassicActionMotionTests.RunCore(entry, actual, x, a, prg, y));
            return null;
        }
        try { ClassicActionMotionTests.RunCore(entry, actual, x, a, prg, y); }
        catch (NotSupportedException e) when (e.Message.Contains("stack page"))
        {
            // The ROM indexed past its animation tables into stack bytes (return addresses);
            // such synthetic states are outside the modelled domain.
            rejected = true;
            return null;
        }
        ClassicActionMotionTests.AssertRam(expected, actual, context);
        return actual;
    }

    /// <summary>Movement bytes whose AD41 category is "none" or one of the eight original targets.</summary>
    private static byte[] ValidMovements(ClassicPrgRom prg) => Enumerable.Range(0, 256).Where(m =>
        Enumerable.Range(0, 2).All(k =>
        {
            int c = prg.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xB097 + ((((m << 1) & 0xFF) + k) & 0xFF))));
            return c >= 0x80 || c < 8;
        }) && (m & 0x7F) < 0x5D).Select(m => (byte)m).ToArray();

    /// <summary>
    /// Bounded match state with synthetic terrain (see <see cref="ClassicPassSetupTests.BoundedState"/>),
    /// players on valid movements and the ball placed near one of them so hitboxes can overlap.
    /// </summary>
    internal static byte[] ContactState(Random random, int i, ClassicPrgRom prg, out byte player)
    {
        byte[] ram = ClassicPassSetupTests.BoundedState(random, i);
        byte[] movements = ValidMovements(prg);
        byte[] common = movements.Where(m => (m & 0x7F) is 1 or 2 or 3 or 7 or 8 or 0x0C or 0x0D or 0x19 or 0x1D or 0x20 or 0x21 or 0x22 or 0x23 or 0x27 or 0x28 or 0x29 or 0x2B or 0x31 or 0x3F).ToArray();
        for (int p = 0; p < 12; p++)
        {
            ram[0x459 + p] = (i + p) % 3 == 0 ? movements[random.Next(movements.Length)] : common[random.Next(common.Length)];
            ram[0xD9 + p] = (byte)(random.Next(8) == 0 ? 0 : 1 + random.Next(255));
            ram[0x46C + p] = (byte)(random.Next(3) == 0 ? random.Next(4) : 0);
            ram[0x94 + p] = (byte)(random.Next(3) == 0 ? random.Next(4) : 0);
            ram[0x386 + p] = (byte)(random.Next(3) == 0 ? random.Next(32) : 0);
            ram[0x360 + p] = 0;
        }
        player = (byte)(i % 12);
        if (player >= 10 && i % 2 == 0) ram[0x67C + player] &= 0x7F;
        if (i % 4 != 0) ram[0x4D6] = (byte)((player + 1 + random.Next(11)) % 12);
        ram[0xD9 + 12] = (byte)(i % 9 == 0 ? 0 : 1);
        ram[0x46C + 12] = (byte)random.Next(4);
        ram[0x94 + 12] = (byte)random.Next(4);
        int bx = (ram[0x314 + player] | ram[0x327 + player] << 8) + random.Next(-24, 25);
        int by = ram[0x34D + player] + random.Next(-12, 13);
        ram[0x320] = (byte)bx; ram[0x333] = (byte)((bx >> 8) & 3);
        ram[0x359] = (byte)by; ram[0x36C] = 0;
        ram[0x392] = (byte)(ram[0x386 + player] + random.Next(-8, 24)); ram[0x3A5] = (byte)(ram[0x392] >= 0x80 && i % 2 == 0 ? 0xFF : 0);
        ram[0x5C] = (byte)(i % 11 == 0 ? 0x04 : i % 13 == 0 ? 0x40 : 0);
        ram[0x57] = (byte)(ram[0x57] | (i % 7 == 0 ? 0x20 : 0));
        ram[0x4F0] = (byte)(i % 4 == 0 ? 0 : random.Next(256)); // ball power
        ram[0x4C9] = (byte)(i % 3 == 0 ? 0 : random.Next(256));
        ram[0x510] = (byte)(i % 5 == 0 ? random.Next(6) : 0);
        ram[0x525] = (byte)(i % 6 == 0 ? random.Next(1, 256) : 0);
        if (i % 4 == 1) ram[0x50D] &= 0x7F;
        return ram;
    }
}
