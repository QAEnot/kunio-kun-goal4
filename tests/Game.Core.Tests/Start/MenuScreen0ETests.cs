using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.n: menu sub-screen $0E (05:B2B2) through far $12 against the ROM. Fresh calls ($59 = $0E) use random RAM
/// with the values the game gives these bytes: $58 = 2; $054A bit 7 random (menu 1's 86AA sets $FF, B3BD clears it);
/// $052A/$052B random (bit 0 = a match was played); $052D = a team of 05:89F9 | $80 (884F); scores $052E/$052F
/// 0..9; $57 = a mode bit of 7..4 (8673) with bits 0..1 in 0..2 (see <see cref="MenuScreen1Tests"/>) and bits 2..3
/// random; $0555/$0557/$0558 and $053E.. random (they accumulate over matches and passwords). Running calls: the
/// screen opened by Core on such an image (tally off, $0555 ≥ $46, $0558 in $10..$23), then 0..60 Core frames with
/// random pads (a frame that leaves is replaced by an empty one); the compared frame has a random pad, Start
/// included. $05CC (pad team) 0 or 1. Sprite palettes $05AF..$05B1 as menu 3 (05:8EC3, 8EA4) leaves them. Also: NMIs on (game state), sound driver idle, queues flushed. NMIs at ECBF and D068 only.
/// </summary>
public class MenuScreen0ETests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xECBF, 0xD068 };

    [SkippableFact]
    public void MenuScreen0EMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0xB2B2);
        var paths = new SortedSet<string>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = Image(random, prg);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"menu E case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $054A={ram[0x54A]:X2} $052A={ram[0x52A]:X2}/{ram[0x52B]:X2} score={ram[0x52E]}:{ram[0x52F]} $0555={ram[0x555]:X2} $0558={ram[0x558]:X2} $57={ram[0x57]:X2} pad={ram[0x08]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) { throw new InvalidOperationException($"{context}: {e.Message}", e); }
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            foreach (string p in Paths(ram, expected)) paths.Add(p);
        }
        output.WriteLine($"05:B2B2: {Cases} ROM calls match, {nmis} NMIs; paths {string.Join(", ", paths)}.");
        string[] required =
        {
            "fresh:no result → F", "fresh:→ 2 (low $0555)", "fresh:→ 2 (few wins)", "fresh:final", "fresh:open",
            "tally:none", "tally:draw", "tally:lost", "tally:lost saturated", "tally:won", "tally:won saturated",
            "0:fading", "0:faded", "1:start entry 0", "1:start entry 1", "1:B", "1:toggle", "1:idle",
        };
        Assert.Empty(required.Except(paths));
    }

    [SkippableFact]
    public void UnsupportedStateThrows()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] ram = new byte[0x800];
        ram[0x58] = 2; ram[0x59] = 0x8E; ram[0x5C9] = 2;                       // past the two-entry table 05:B2EC
        Assert.Throws<NotSupportedException>(() => ClassicMenuScreen0E.Step(ram, prg));
    }

    private static IEnumerable<string> Paths(byte[] before, byte[] after)
    {
        if (before[0x59] < 0x80)
        {
            if (before[0x54A] < 0x80) { yield return "fresh:no result → F"; yield break; }
            if (((before[0x52A] | before[0x52B]) & 1) == 0) yield return "tally:none";
            else if (before[0x52E] == before[0x52F]) yield return "tally:draw";
            else if (before[0x52E] < before[0x52F]) yield return before[0x557] == 0xFF ? "tally:lost saturated" : "tally:lost";
            else yield return after[0x555] == 0xFF ? "tally:won saturated" : "tally:won";
            if ((after[0x59] & 0x7F) == 0x0E) yield return "fresh:open";
            else if (after[0x59] == 0x0F) yield return "fresh:final";
            else yield return after[0x555] < 0x46 ? "fresh:→ 2 (low $0555)" : "fresh:→ 2 (few wins)";
            yield break;
        }
        if (before[0x5C9] == 0) { yield return before[0x5B2] >= 0x80 ? "0:faded" : "0:fading"; yield break; }
        int pad = before[0x08];
        int code = (pad & 0x30) != 0 ? ((pad & 0x10) != 0 ? 1 : 2)
            : pad >= 0x80 ? 3 : (pad & 0x40) != 0 ? 4 : (pad & 0x0F) != 0 ? 5 : 0;
        int cursor = before[0x5CA] >= 0x80 ? 0 : before[0x5CA];
        yield return code switch
        {
            1 or 3 => $"1:start entry {cursor}",
            4 => "1:B",
            5 => "1:toggle",
            _ => "1:idle",
        };
    }

    private static void Step(byte[] ram, ClassicPrgRom prg, byte[] before)
    {
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
        ram[0xF7] = 0x80;                                                       // C344: $F7 = $80 during the call
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true))
        {
            ClassicHalfTimeMenu.Dispatch(ram, prg, 0x805A, ram[0x59]);
            ClassicMenuScreen0E.Step(ram, prg);
        }
        ram[0x4E] = 6;
        ram[0xF7] = before[0xF7];
    }

    private static byte[] Image(Random random, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x58] = 2;
        ram[0x59] = 0x0E;
        ram[0x4F] = 0x80;
        ram[0x4C] = (byte)((ram[0x4C] | 0x80) & 0xFB);
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0x690] = ram[0x691] = ram[0x692] = 0;
        ram[0xF4] = 0;
        ClassicSoundDriver.Request(ram, prg, 0);
        // Sprite palettes $05AF..$05B1 (B2F0 sets only $05AE): as menu 3 (8E3C) leaves them before the match.
        ram[0x5AF] = prg.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x8EC3 + random.Next(16))));
        int row = 3 * random.Next(5);
        ram[0x5B0] = prg.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x8EA5 + row)));
        ram[0x5B1] = prg.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x8EA6 + row)));
        ram[0x5CC] = (byte)random.Next(2);                                      // team of the pad (8355: 0; half time: 0/1)
        ram[0x54A] = (byte)(random.Next(5) == 0 ? random.Next(0x80) : 0xFF);
        int team = prg.ReadByte(ClassicRomAddress.Source(5, (ushort)(0x89F9 + 2 * random.Next(12))));
        ram[0x52D] = (byte)(team | 0x80);
        ram[0x52E] = (byte)random.Next(10);
        ram[0x52F] = (byte)random.Next(10);
        ram[0x57] = (byte)((0x10 << random.Next(4)) | random.Next(3) | (random.Next(4) << 2));
        if (random.Next(10) == 0) ram[0x557] = 0xFF;
        if (random.Next(4) == 0) ram[0x555] = (byte)random.Next(0xE0, 0x100);
        ram[0x558] = (byte)(random.Next(3) switch { 0 => random.Next(0x10), 1 => random.Next(0x10, 0x24), _ => random.Next(256) });
        bool running = random.Next(3) != 0;
        if (!running) { ram[0x08] = MenuScreen2Tests.WalkPad(random); return ram; }
        ram[0x54A] = 0xFF;
        ram[0x52A] &= 0xFE; ram[0x52B] &= 0xFE;                                 // no tally: the open screen is certain
        ram[0x555] = (byte)random.Next(0x46, 0x100);
        ram[0x558] = (byte)random.Next(0x10, 0x24);
        ram[0x08] = 0;
        Step(ram, prg, ram);
        MenuScreen2Tests.EndOfFrame(ram);
        Assert.Equal(0x8E, ram[0x59]);
        for (int f = random.Next(61); f > 0; f--)
        {
            byte[] saved = (byte[])ram.Clone();
            ram[0x08] = MenuScreen2Tests.WalkPad(random);
            if ((ram[0x08] & 0x10) != 0 || ram[0x08] >= 0x80) ram[0x08] = 0;     // A/Start leave the screen
            Step(ram, prg, ram);
            MenuScreen2Tests.EndOfFrame(ram);
            if (ram[0x59] != 0x8E) { saved.CopyTo(ram, 0); break; }
        }
        ram[0x08] = random.Next(5) == 0 ? (byte)0x10 : MenuScreen2Tests.WalkPad(random);
        return ram;
    }
}
