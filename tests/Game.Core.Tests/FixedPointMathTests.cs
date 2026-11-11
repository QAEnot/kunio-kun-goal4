using Kunio.Game.Core;

namespace Kunio.Game.Core.Tests;

public class FixedPointMathTests
{
    [Theory]
    [InlineData(0, -1, 0xFFFFFF)]
    [InlineData(0xFFFFFF, 1, 0)]
    [InlineData(0xFF, 1, 0x100)]
    [InlineData(0xFFFF, 1, 0x10000)]
    [InlineData(0x10000, -1, 0xFFFF)]
    [InlineData(0, -32768, 0xFF8000)]
    [InlineData(0xFFFFFF, 32767, 0x7FFE)]
    public void PreservesCarrySignAndWrap(int position, short velocity, int expected) =>
        Assert.Equal(expected, FixedPointMath.AddVelocity(position, velocity));
}
