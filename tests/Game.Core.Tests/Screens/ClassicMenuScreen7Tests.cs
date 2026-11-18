using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen7Tests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen7Tests(ITestOutputHelper output) => this.output = output;

    [SkippableFact]
    public void MenuScreen7MatchesRom() => MenuScreenRomCheck.Run(output, 7, 6, 0x97F5);
}
