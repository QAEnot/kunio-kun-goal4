using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen9Tests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen9Tests(ITestOutputHelper output) => this.output = output;

    [SkippableFact]
    public void MenuScreen9MatchesRom() => MenuScreenRomCheck.Run(output, 9, 3, 0x8893, (random, ram) =>
    {
        if (random.Next(4) != 0) ram[0x08] &= 0x0F;                             // mostly no button: A/B/Select/Start leave through D062
    });
}
