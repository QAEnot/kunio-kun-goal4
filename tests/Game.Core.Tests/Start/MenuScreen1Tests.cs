using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.g: menu sub-screen 1 (05:8338) through far $12 (07:C344, A = $12, r6 = 12, r7 = 13) against the ROM.
/// Inputs are states the game has there, made by Core code that is itself ROM-tested: random RAM, the title's
/// sub 8 setup and sub 9 frames (E3.3.e.1.c), sub A until Start leaves for the menus ($58 = 2, $59 = 0;
/// E3.3.e.1.d), 05:8083 ($59 := 1), then 0..80 frames of this screen with random pads without Start (Start leaves
/// it). The compared frame has a random pad, Start included. In a third of the cases the cursor $05CA (within the
/// state's entry count, or off) and the low bits 0..2 of $57 are randomised to reach the rarer entries.
/// NMIs at the two waits only: the screen loader's ECBF (ECA9) and D062's wait for $51 (D068). Not
/// <see cref="SubroutineRunner.NmiOnWaitLoop"/>: 81DD's <c>BMI $81FF</c> is a branch to itself that is not taken
/// for the game's cursor targets, and an NMI there would land in the middle of the frame. RAM compared except the stack page
/// ($0130..$013C included).
/// </summary>
public class MenuScreen1Tests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xECBF, 0xD068 };
    private static readonly int[] Entries = { 0, 4, 7, 3, 10 };                 // cursor entries per state (8596 tables)

    [SkippableFact]
    public void MenuScreen1MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0x8338);
        var paths = new SortedSet<string>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = Image(random, prg);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"menu 1 case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $57={ram[0x57]:X2} $5D={ram[0x5D]:X2} pad={ram[0x08]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) { throw new InvalidOperationException($"{context}: {e.Message}", e); }
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            foreach (string p in Paths(ram, expected, prg)) paths.Add(p);
        }
        output.WriteLine($"05:8338: {Cases} ROM calls match, {nmis} NMIs; paths {string.Join(", ", paths)}.");
        string[] required =
        {
            "fresh", "0:fading", "0:faded",
            "1:enter", "1:none", "1:start", "1:A", "1:B", "1:move", "1:idle",
            "2:enter", "2:start", "2:A", "2:A password", "2:B", "2:move", "2:idle",
            "3:enter", "3:start", "3:A", "3:B", "3:move", "3:idle",
            "4:enter", "4:start", "4:A", "4:B", "4:up", "4:down", "4:left", "4:right", "4:left wrap", "4:right wrap", "4:idle",
            "leave 0", "leave 1", "leave 2", "leave 3", "password valid", "password invalid",
        };
        Assert.Empty(required.Except(paths));
    }

    [SkippableFact]
    public void PasswordTextMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x8A79);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            for (int y = 0; y < 10; y++) ram[0x46E + y] &= 0x0F;                // characters are nibbles (8549)
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0x8A79, expected, new CpuRegisters(0, 0, 0), 0, 10, 11);
            Assert.False(result.UnknownRead, $"8A79 case {i}");
            ClassicMenuScreen1.PasswordText(actual);
            ClassicActionMotionTests.AssertRam(expected, actual, $"8A79 case {i}");
        }
        output.WriteLine($"05:8A79: {Cases} ROM calls match.");
    }

    [SkippableFact]
    public void UnsupportedInputsThrow()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 200_000 };
        // State 5+ reads past the five-entry table 05:834B (not a game state).
        byte[] ram = new byte[0x800];
        ram[0x58] = 2; ram[0x59] = 0x81; ram[0x5C9] = 5;
        Assert.Throws<NotSupportedException>(() => ClassicMenuScreen1.Step(ram, prg));
        // State 2 entered with no mode bit ($57 = 0): 863A loops forever in the original.
        ram = new byte[0x800];
        ram[0x58] = 2; ram[0x59] = 0x81; ram[0x5C9] = 2; ram[0x5CA] = 0xFF; ram[0x57] = 0;
        var hang = Assert.Throws<InvalidOperationException>(() => runner.Call(0x8338, (byte[])ram.Clone(), new CpuRegisters(0, 0, 0), 0, 10, 11));
        Assert.Matches(@"PC \$864[2-9A-F]", hang.Message);
        Assert.Throws<NotSupportedException>(() => ClassicMenuScreen1.Step(ram, prg));
    }

    private static IEnumerable<string> Paths(byte[] before, byte[] after, ClassicPrgRom prg)
    {
        if (before[0x59] < 0x80) { yield return "fresh"; yield break; }
        int state = before[0x5C9];
        int pad = before[0x08];
        int code = (pad & 0x30) != 0 ? ((pad & 0x10) != 0 ? 1 : 2)
            : pad >= 0x80 ? 3 : (pad & 0x40) != 0 ? 4 : (pad & 1) != 0 ? 8 : (pad & 2) != 0 ? 7 : (pad & 4) != 0 ? 6 : (pad & 8) != 0 ? 5 : 0;
        if (state == 0) { yield return before[0x5B2] >= 0x80 ? "0:faded" : "0:fading"; yield break; }
        if (before[0x5CA] >= 0x80) yield return $"{state}:enter";
        if (state == 1 && before[0x5CA] >= 0x80 && (before[0x57] & 0xF0) == 0) yield return "1:none";
        if (code == 1 || (state == 3 && code == 3))
        {
            yield return code == 3 ? "3:A" : $"{state}:start";
            int index = after[0x59] switch { 0x0E => 0, 0x06 => 3, _ => (after[0x57] & 0x40) != 0 ? 1 : 2 };
            yield return $"leave {index}";
            yield return ClassicMenu1Helpers.DecodePassword((byte[])before.Clone(), prg) ? "password valid" : "password invalid";
            yield break;
        }
        if (state == 4)
        {
            int cursor = before[0x5CA] >= 0x80 ? 0 : before[0x5CA];
            yield return code switch
            {
                3 => "4:A", 4 => "4:B", 5 => "4:up", 6 => "4:down",
                7 => cursor == 0 ? "4:left wrap" : "4:left", 8 => cursor == 9 ? "4:right wrap" : "4:right",
                _ => "4:idle",
            };
            if (code == 7 && cursor != 0) yield return "4:left";
            if (code == 8 && cursor != 9) yield return "4:right";
            yield break;
        }
        yield return code switch
        {
            3 => state == 2 && after[0x5C9] == 4 ? "2:A password" : $"{state}:A",
            4 => $"{state}:B",
            >= 5 => $"{state}:move",
            _ => $"{state}:idle",
        };
    }

    // Far $12 as the main loop calls it: the wrapper's effects, 8055's dispatch (05:805A), 8338.
    private static void Step(byte[] ram, ClassicPrgRom prg, byte[] before)
    {
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true))
        {
            ClassicHalfTimeMenu.Dispatch(ram, prg, 0x805A, ram[0x59]);
            ClassicMenuScreen1.Step(ram, prg);
        }
        ram[0x4E] = 6;
        ram[0xF7] = before[0xF7];
    }

    private static void TitleStep(byte[] ram, ClassicPrgRom prg)
    {
        byte f7 = ram[0xF7];
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(ram, prg);
        ram[0x4E] = 6;
        ram[0xF7] = f7;
        EndOfFrame(ram);
    }

    // Between steps of the main loop: queues flushed and the sprite list reset (07:C28A), $0300 advanced (C486).
    private static void EndOfFrame(byte[] ram)
    {
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0xF4] = 0;
        ram[0x300]++;
    }

    private static byte WalkPad(Random random) => random.Next(16) switch
    {
        < 7 => 0,
        < 9 => 0x80,                                                            // A
        < 10 => 0x40,                                                           // B
        10 => 0x20,                                                             // Select
        11 => 0x01, 12 => 0x02, 13 => 0x04, 14 => 0x08,
        _ => (byte)(random.Next(256) & 0xCF),
    };

    private static byte[] Image(Random random, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x58] = 1;
        ram[0x4F] = 0x80;
        ram[0x4C] = (byte)((ram[0x4C] | 0x80) & 0xFB);                          // NMIs on, PPU increment +1
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0x690] = ram[0x691] = ram[0x692] = 0;
        ram[0xF4] = 0;
        ClassicSoundDriver.Request(ram, prg, 0);
        // $57 bits 0..1 are never 3: power-on clears the zero page (EF0A), 860C writes 1, 86A0 writes the state-3
        // cursor 0..2. With 3 the state-3 cursor reads past its three-entry table 05:85D2.
        if ((ram[0x57] & 3) == 3) ram[0x57] ^= (byte)(1 << random.Next(2));
        ram[0x59] = 0x08;
        TitleStep(ram, prg);                                                    // AC43
        for (int f = 0; f < 200 && ram[0x59] == 0x09; f++) { ram[0x08] = 0; TitleStep(ram, prg); }
        Assert.Equal(0x0A, ram[0x59]);
        for (int f = 0; f < 400 && ram[0x58] == 1; f++) { ram[0x08] = (byte)(f > 2 ? 0x10 : 0); TitleStep(ram, prg); }
        Assert.Equal(2, ram[0x58]);
        Assert.Equal(0, ram[0x59]);
        ram[0x59] = 1;                                                          // far $12 sub 0 = 05:8083
        EndOfFrame(ram);
        int frames = random.Next(8) == 0 ? 0 : random.Next(1, 81);
        for (int f = 0; f < frames; f++)
        {
            byte[] saved = (byte[])ram.Clone();
            ram[0x08] = f == 0 ? (byte)0 : WalkPad(random);
            bool kept;
            try { Step(ram, prg, ram); kept = ram[0x59] == 0x81; }               // A in state 3 leaves the screen
            catch (NotSupportedException) { kept = false; }                     // a cursor move the original hangs on
            if (!kept)
            {
                saved.CopyTo(ram, 0);
                ram[0x08] = 0;
                Step(ram, prg, ram);
            }
            EndOfFrame(ram);
        }
        if (frames > 0 && random.Next(3) == 0 && ram[0x5C9] != 0)
        {
            int entries = Entries[ram[0x5C9]];
            ram[0x5CA] = (byte)(random.Next(5) == 0 ? 0xFF : random.Next(3) == 0 ? entries - 1 : random.Next(entries));
            ram[0x57] = (byte)((ram[0x57] & 0xF8) | random.Next(3) | (random.Next(2) << 2));
        }
        if (random.Next(2) == 0)                                                // a valid password: the tenth character chosen
            for (int c = 0; c < 0x10; c++)
            {
                ram[0x477] = (byte)c;
                if (ClassicMenu1Helpers.DecodePassword((byte[])ram.Clone(), prg)) break;
            }
        ram[0x08] = random.Next(6) == 0 ? (byte)0x10 : WalkPad(random);
        return ram;
    }
}
