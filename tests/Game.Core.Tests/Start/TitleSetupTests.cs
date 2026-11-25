using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.b: title sub-screens 0..3 and B (02:AA88, AAD9, AB78, ABDE, ABCE) through far $18 (07:C344, A = $18)
/// against the ROM. NMIs: ECA9's wait (branch to itself, inside E828) and the waits AE41 (AE3D), D191/D1A2 (D036),
/// D068 (D062), all FBDF variants since $4F = $80.
/// <para>RAM constraints (values the game has at these points): $58 = 1 (or 3, to reach AE65's other branch),
/// $59 = the sub-screen, $4F = $80 (AA8A, kept through the title), VRAM queues idle ($0693/$06B6/$06D9 = $FF, the
/// NMI flushes them every frame) with increments $0690..$0692 = 0, the sound driver silenced (00:8166) or playing
/// the title music, sprite list length $F4 &lt; $10 (reset every frame). Counters the branches test
/// ($93, $A0, $94, $95, $96, $05B2, $0589/$058A, $08) are biased towards their boundaries.</para>
/// </summary>
public class TitleSetupTests(ITestOutputHelper output)
{
    private const int CasesPerSub = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xAE41, 0xD191, 0xD1A2, 0xD068 };
    private static readonly byte[] Subs = { 0x00, 0x01, 0x02, 0x03, 0x0B };

    [SkippableFact]
    public void SubScreensMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0xAA6B);
        var paths = new SortedSet<string>();
        var counts = new Dictionary<byte, int>();
        long nmis = 0;
        foreach (byte sub in Subs)
        {
            for (int i = 0; i < CasesPerSub; i++)
            {
                byte[] ram = Image(random, sub, prg);
                foreach (string p in Paths(ram, prg)) paths.Add(p);
                byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
                string context = $"title sub {sub:X} case {i} ($58={ram[0x58]} $93={ram[0x93]:X2} $A0={ram[0xA0]:X2} $94={ram[0x94]:X2} $95={ram[0x95]:X2} $96={ram[0x96]:X2} $05B2={ram[0x5B2]:X2} $08={ram[0x08]:X2})";
                runner.InitialPpuControl = ram[0x4C];                           // the game writes $2000 from its shadow
                SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x18, 0, 0), 0, 12, 13);
                Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
                nmis += runner.LastNmiCount;
                actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));   // far-call wrapper
                actual[0x4E] = 6;
                using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(actual, prg);
                actual[0x4E] = 6;                                               // the wrapper's bank restore (EED3)
                actual[0xF7] = ram[0xF7];                                       // C362: the wrapper restores $F7 (AE49 clears it)
                ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
                if (sub == 0x0B) paths.Add(expected[0x59] == 3 ? "B:done" : "B:running");   // ABD4..ABDB, from the result
                counts[sub] = counts.GetValueOrDefault(sub) + 1;
            }
        }
        output.WriteLine($"far $18: {string.Join(", ", counts.Select(c => $"sub {c.Key:X}: {c.Value}"))} ROM calls match, {nmis} NMIs.");
        output.WriteLine("paths: " + string.Join(", ", paths));
        string[] required =
        {
            "0", "1:fade", "1:no-fade", "1:early", "1:palette", "1:attributes", "1:brighten", "ball:leave-fade", "ball:leave-screen3",
            "2", "3:start", "3:timer", "3:wait", "B:done", "B:running",
            "kicker:B03D", "kicker:B041", "kicker:B049-table", "kicker:B054", "kicker:idle",
        };
        Assert.Empty(required.Except(paths));
    }

    [SkippableFact]
    public void OtherSubScreensAreRejected()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        foreach (byte sub in new byte[] { 7, 0x0C }                                    // 4 is the attract demo (E3.3.e.1.e))
        {
            byte[] ram = new byte[0x800];
            ram[0x58] = 1; ram[0x59] = sub;
            Assert.Throws<NotSupportedException>(() => ClassicTitleSetup.Step(ram, prg));
        }
    }

    private static byte[] Image(Random random, byte sub, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x58] = (byte)(random.Next(4) == 0 ? 3 : 1);
        ram[0x59] = sub;
        ram[0x4F] = 0x80;
        ram[0x4C] |= 0x80;                                                      // NMI on (C40E), as everywhere after power-on
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0x690] = ram[0x691] = ram[0x692] = 0;
        // Sound driver state $0700..$07E6: silence (00:8166, as after power-on's C3FA), sometimes with the title
        // music (sound 1, AB B2) already playing for a while; random driver state would follow random stream pointers.
        ClassicSoundDriver.Request(ram, prg, 0);
        if (random.Next(2) == 0)
        {
            ClassicSoundDriver.Request(ram, prg, 1);
            for (int f = random.Next(200); f > 0; f--) ClassicSoundDriver.Update(ram, prg);
        }
        ram[0xF4] = (byte)random.Next(0x10);
        ram[0x93] = (byte)(random.Next(2) == 0 ? 1 : random.Next(256));     // object $0C timer
        ram[0xA0] = (byte)(random.Next(3) == 0 ? random.Next(256) : random.Next(0, 10));
        ram[0x94] = (byte)(random.Next(3) switch { 0 => random.Next(1, 3), 1 => 0x80 | random.Next(0x80), _ => random.Next(256) });
        ram[0x95] = (byte)random.Next(0, 0x1A);
        ram[0x96] = (byte)random.Next(0, 0x0A);
        if (random.Next(3) == 0) ram[0x5B2] |= 0x80;
        ram[0x08] = (byte)(random.Next(3) == 0 ? ram[0x08] | 0x10 : ram[0x08] & 0xCF);
        if (random.Next(2) == 0) { ram[0x589] = 1; ram[0x58A] = (byte)random.Next(1, 3); }
        // Palette numbers $05AC..$05B1 (indices into 07:D2FB/D1B7) are set by the sub-screen before: sub 0's AE49
        // clear, screen load and palettes for sub 1, sub 2's for subs 3 and B. They are taken from Core running that
        // sub-screen on a copy (the ROM comparison of subs 0 and 2 checks those values).
        if (sub is 1 or 3 or 0x0B)
        {
            byte[] before = (byte[])ram.Clone();
            before[0x59] = (byte)(sub == 1 ? 0 : 2);
            before[0x58] = 1;
            using (ClassicNmi.Enter(prg, null, false))
            {
                if (sub == 1) ClassicTitleSetup.Sub0(before, prg); else ClassicTitleSetup.Sub2(before, prg);
            }
            before.AsSpan(0x5AC, 6).CopyTo(ram.AsSpan(0x5AC));
            if (sub == 1)
            {
                ram[0x5AC] = random.Next(3) == 0 ? before[0x5AC] : prg.ReadByte(ClassicRomAddress.Source(2, (ushort)(0xAB40 + random.Next(8))));
                if (random.Next(4) == 0) { ram[0x5AE]++; ram[0x5AF]++; ram[0x5B0]++; }
            }
        }
        return ram;
    }

    /// <summary>The branches a call takes, derived from the inputs (only for the first-level decisions).</summary>
    private static IEnumerable<string> Paths(byte[] ram, ClassicPrgRom prg)
    {
        byte sub = ram[0x59];
        bool ballStep = sub is 0 or 1;
        if (sub == 0) yield return "0";
        if (sub == 2) yield return "2";
        if (ballStep)
        {
            // AE01 after sub 0's INC $93 / DEC $A0, or directly for sub 1.
            int timer = sub == 0 ? (ram[0x93] + 1) & 0xFF : ram[0x93];
            int frame = sub == 0 ? (ram[0xA0] - 1) & 0xFF : ram[0xA0];
            if (timer == 1 && frame + 1 >= 9) yield return ram[0x58] == 3 ? "ball:leave-screen3" : "ball:leave-fade";
        }
        if (sub == 1)
        {
            yield return (ram[0x5B2] & 0x80) == 0 ? "1:fade" : "1:no-fade";
            int frame = ram[0x93] == 1 && ram[0xA0] + 1 < 9 ? ram[0xA0] + 1 : ram[0xA0];
            if (ram[0x93] == 1 && ram[0xA0] + 1 >= 9) yield break;
            if (frame < 2) { yield return "1:early"; yield break; }
            if (ram[0x96] < 8) yield return "1:palette";
            if (ram[0x95] < 0x17) yield return "1:attributes";
            if (frame == 7) yield return "1:brighten";
        }
        if (sub is 2 or 3 or 0x0B)
        {
            int timer = sub == 2 ? (ram[0x93] + 1) & 0xFF : ram[0x93];
            int f0 = sub == 2 ? (ram[0x94] - 1) & 0xFF : ram[0x94];
            if (timer != 1) yield return "kicker:idle";
            else if ((f0 & 0x80) == 0) yield return f0 == 1 ? "kicker:B041" : "kicker:B03D";
            else
            {
                int y = ((ram[0xA0] + 1) << 1) & 0xFF;
                yield return prg.ReadByte(ClassicRomAddress.Source(2, (ushort)(0xB06F + y))) < 0x80 ? "kicker:B049-table" : "kicker:B054";
            }
        }
        if (sub == 3)
        {
            if ((ram[0x08] & 0x30) != 0) yield return "3:start";
            else if (ram[0x589] == 1 && ram[0x58A] == 1) yield return "3:timer";
            else yield return "3:wait";
        }
    }
}
