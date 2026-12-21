using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

public sealed class StadiumPatchTests
{
    [Fact]
    public void TurnsAreLosslessForNonSquareSelections()
    {
        var p = new StadiumPatch(3, 2, [1, 2, 0, 4, 5, 64]);
        var right = p.Turn(PixelTurn.Clockwise);
        Assert.Equal((2, 3), (right.Width, right.Height));
        Assert.Equal(new byte[] { 4, 1, 5, 2, 64, 0 }, right.Pixels.ToArray());
        Assert.Equal(p.Pixels.ToArray(), right.Turn(PixelTurn.Counterclockwise).Pixels.ToArray());
        Assert.Equal(new byte[] { 0, 2, 1, 64, 5, 4 }, p.Turn(PixelTurn.MirrorX).Pixels.ToArray());
        Assert.Equal(new byte[] { 4, 5, 64, 1, 2, 0 }, p.Turn(PixelTurn.MirrorY).Pixels.ToArray());
        Assert.Equal(new byte[] { 0, 4, 5, 0, 0, 0 }, p.Shift(1, -1).Pixels.ToArray());
    }

    [Fact]
    public void OverlappingPasteHonoursTransparencyAndRejectsOverflow()
    {
        byte[] source = [1, 0, 3, 4, 5, 6];
        var p = new StadiumPatch(3, 2, source);
        var block = p.Crop(0, 0, 2, 2);
        Assert.Equal(new byte[] { 1, 1, 0, 4, 4, 5 }, p.Paste(1, 0, block).Pixels.ToArray());
        Assert.Equal(new byte[] { 1, 1, 3, 4, 4, 5 }, p.Paste(1, 0, block, true).Pixels.ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => p.Paste(2, 0, block));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.Crop(-1, 0, 1, 1));
        source[0] = 9;
        Assert.Equal(1, p.Pixels.Span[0]);
    }

    [Fact]
    public void FillRespectsRegionAndFourWayConnectivity()
    {
        var p = new StadiumPatch(3, 3, [0, 0, 1, 0, 1, 0, 0, 0, 0]);
        var filled = p.Crop(1, 0, 2, 3).Fill(1, 2, 2);
        Assert.Equal(new byte[] { 0, 0, 1, 0, 1, 2, 0, 2, 2 }, p.Paste(1, 0, filled).Pixels.ToArray());
        Assert.Same(filled, filled.Fill(1, 2, 2));
    }
}
