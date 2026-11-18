using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen8Tests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen8Tests(ITestOutputHelper output) => this.output = output;

    [SkippableFact]
    public void MenuScreen8MatchesRom() => MenuScreenRomCheck.Run(output, 8, 2, 0xA0E0, (random, ram) =>
    {
        // object 0 is the figure A0F4 starts with movement 8 (05:919A); bounded like the menu 4 test
        ram[0x459] = (byte)(8 | (random.Next(2) << 7));
        ram[0x94] = 0; ram[0x87] = (byte)random.Next(4); ram[0x46C] = 0;
        ram[0x529] = (byte)random.Next(20);                                 // team id: 05:BFA2 has 20 text entries
        if (random.Next(4) != 0) ram[0x08 + ram[0x5CC]] &= 0x0F;             // mostly no button: any of A/B/Select/Start leaves through D062
    });
}
