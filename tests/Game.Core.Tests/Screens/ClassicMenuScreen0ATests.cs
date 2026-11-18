using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen0ATests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen0ATests(ITestOutputHelper output) => this.output = output;

    [SkippableFact]
    public void MenuScreen0AMatchesRom() => MenuScreenRomCheck.Run(output, 0x0A, 2, 0xA281, (random, ram) =>
    {
        ram[0x459] = (byte)(9 | (random.Next(2) << 7));                        // object 0: figure with movement 9 (A2F7)
        ram[0x94] = 0; ram[0x87] = (byte)random.Next(4); ram[0x46C] = 0;
        ram[0x5D1] = (byte)random.Next(0x30);                                   // a player number
        ram[0x606] = (byte)(ram[0x5D1] + 1);
        if (random.Next(2) == 0) ram[0x5B2] |= 0x80;                            // fade finished: the text writer runs
    });

    [SkippableFact]
    public void TextWriterMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 20000 };
        var random = new Random(0xAE86);
        int compared = 0, unknown = 0, crashes = 0;
        var modes = new int[8];
        for (int i = 0; i < 20000; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0x606] = (byte)random.Next(0x31);
            ram[0x60A] = (byte)(random.Next(2) == 0 ? 0xFF : 0);
            ram[0x609] = (byte)random.Next(0x80);
            ram[0x60B] = (byte)random.Next(0x40);
            if (random.Next(3) == 0) ram[0x60C] = 1;
            if (random.Next(3) == 0) ram[0x605] = (byte)(0x80 | (ram[0x605] & 0x0C)); // writing characters
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result;
            try { result = runner.Call(0xC317, expected, new CpuRegisters(0, 0, 0), 0, 10, 11); }
            catch (Exception e) when (e is UnsupportedOpcodeException || e is InvalidOperationException)
            {
                // commands $FA+ jump past 00:B05F into other code: Core must refuse them
                Assert.Throws<NotSupportedException>(() => ClassicTextWriter.Run(actual, prg));
                crashes++;
                continue;
            }
            if (result.UnknownRead) { unknown++; continue; }
            try { ClassicTextWriter.Run(actual, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("00:B05F")) { crashes++; continue; } // $FA -> 00:84A9 (sound engine code)
            ClassicActionMotionTests.AssertRam(expected, actual, $"C317 case {i} ($0605={ram[0x605]:X2} $0604={ram[0x604]:X2} $060C={ram[0x60C]:X2})");
            compared++;
            int m = ram[0x605];
            modes[m < 0x80 ? 0 : (m & 0x40) != 0 ? 1 : (m & 0x20) != 0 ? 2 : (m & 0x10) != 0 ? 3 : (m & 0x0C) != 0 ? 4 : 5]++;
        }
        output.WriteLine($"07:C317 (00:AE86): {compared} ROM calls match; {unknown} read unmodelled memory, {crashes} commands past the table; modes {string.Join(",", modes)}.");
        Assert.True(compared > 15000 && modes.Take(6).All(n => n > 500));
    }
}
