using Kunio.Game.Presentation;

namespace Kunio.Game.Presentation.Tests;

public sealed class ScaffoldTests
{
    [Fact]
    public void ScreenIsTheNesVisibleArea()
    {
        Assert.Equal(256, PresentationInfo.ScreenWidth);
        Assert.Equal(240, PresentationInfo.ScreenHeight);
    }
}
