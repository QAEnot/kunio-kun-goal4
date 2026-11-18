using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen0FTests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen0FTests(ITestOutputHelper output) => this.output = output;

    [SkippableFact]
    public void MenuScreen0FMatchesRom() => MenuScreenRomCheck.Run(output, 0x0F, 3, 0xB47C, (random, ram) =>
    {
        ram[0x5B] = (byte)(random.Next(2) == 0 ? 4 : random.Next(0x10));      // 4 = opened from the half-time menu
        ram[0x54A] = (byte)random.Next(4);                                      // bracket round (05:B501 has 4 entries)
        for (int i = 0; i < 10; i++)
            ram[0x54B + i] = (byte)(random.Next(4) == 0 ? 0 : random.Next(0x10) | (random.Next(2) << 7));
        if (random.Next(4) != 0) ram[0x08] &= 0x0F;                             // mostly no button
    });
}
