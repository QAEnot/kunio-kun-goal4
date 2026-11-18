using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen0BTests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen0BTests(ITestOutputHelper output) => this.output = output;

    [SkippableFact]
    public void MenuScreen0BMatchesRom() => MenuScreenRomCheck.Run(output, 0x0B, 2, 0xA576, (random, ram) =>
    {
        ram[0x459] = (byte)(7 | (random.Next(2) << 7));                        // object 0: figure with movement 7 (A58D)
        ram[0x94] = 0; ram[0x87] = (byte)random.Next(4); ram[0x46C] = 0;
        ram[0x5CA] = (byte)(random.Next(4) == 0 ? 8 : random.Next(4) == 0 ? 0xFF : random.Next(8));
        ram[0x5CB] = (byte)random.Next(0x51);                                   // sound test number (clamped to $50)
    });
}
