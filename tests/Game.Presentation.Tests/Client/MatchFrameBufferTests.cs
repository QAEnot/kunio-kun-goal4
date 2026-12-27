using Kunio.Client.Video;
using Change = Kunio.Client.Video.MatchFrameBuffer.Change;

namespace Kunio.Game.Presentation.Tests.Client;

public sealed class MatchFrameBufferTests
{
    [Theory]
    [InlineData(256, 240)]
    [InlineData(416, 234)]
    [InlineData(640, 256)]
    public void SteadyPictureReusesStorage(int width, int height)
    {
        var buffer = new MatchFrameBuffer();
        var content = (0, 0, width, height);
        Assert.Equal(Change.Size, buffer.Arrange(width, height, content));
        byte[] rgb = buffer.Rgb;
        Assert.Equal(width * height * 3, rgb.Length);
        Assert.Equal(Change.None, buffer.Arrange(width, height, content));
        Assert.Same(rgb, buffer.Rgb);
    }

    [Fact]
    public void MovingCropAndChangingStrideKeepTheTextureSize()
    {
        var buffer = new MatchFrameBuffer();
        buffer.Arrange(480, 270, (32, 18, 416, 234));
        byte[] rgb = buffer.Rgb;
        Assert.Equal(Change.Position, buffer.Arrange(480, 270, (0, 3, 416, 234)));
        Assert.Equal(Change.Position, buffer.Arrange(854, 240, (0, 3, 416, 234)));
        Assert.Same(rgb, buffer.Rgb);
        Assert.Equal(Change.Size, buffer.Arrange(427, 342, (0, 18, 427, 306)));
        Assert.NotSame(rgb, buffer.Rgb);
        Assert.Equal(427 * 306 * 3, buffer.Rgb.Length);
    }

    [Fact]
    public void SameAreaWithDifferentDimensionsStillResizes()
    {
        var buffer = new MatchFrameBuffer();
        buffer.Arrange(4, 4, (0, 0, 4, 2));
        Assert.Equal(Change.Size, buffer.Arrange(4, 4, (0, 0, 2, 4)));
        Assert.Equal((0, 0, 2, 4), buffer.Content);
    }

    [Fact]
    public void PendingFramesUseTheirOwnStrideOriginAndPaletteAfterAResize()
    {
        var buffer = new MatchFrameBuffer();
        var system = new byte[192];
        system[3] = 9;
        var palette = new NesPalette(system);
        byte[] indices = [0, 1, 0, 0, 0, 64, 1, 0, 0, 1, 64, 0];
        buffer.Arrange(4, 3, (1, 1, 2, 2));
        buffer.Convert(palette, indices, [6, 7, 8]);
        Assert.Equal(new byte[] { 6, 7, 8, 9, 0, 0, 9, 0, 0, 6, 7, 8 }, buffer.Rgb);
        buffer.Arrange(3, 4, (0, 0, 2, 2));
        buffer.Convert(palette, indices, null);
        Assert.Equal(new byte[] { 0, 0, 0, 9, 0, 0, 0, 0, 0, 0, 0, 0 }, buffer.Rgb);
        buffer.Arrange(4, 3, (1, 1, 2, 2));
        buffer.Convert(palette, indices, null);
        Assert.Equal(new byte[] { 0, 0, 0, 9, 0, 0, 9, 0, 0, 0, 0, 0 }, buffer.Rgb);
    }
}
