using System;

namespace Kunio.Client.Video;

/// <summary>Geometry of the picture actually dequeued. After a resize the queue can still
/// contain frames from the previous canvas. Only the visible area needs RGB storage.</summary>
internal sealed class MatchFrameBuffer
{
    internal enum Change { None, Position, Size }

    public int CanvasWidth { get; private set; }
    public int CanvasHeight { get; private set; }
    public (int X, int Y, int Width, int Height) Content { get; private set; }
    public byte[] Rgb { get; private set; } = [];

    public Change Arrange(int width, int height, (int X, int Y, int Width, int Height) content)
    {
        if (width == CanvasWidth && height == CanvasHeight && content == Content) return Change.None;
        bool resize = content.Width != Content.Width || content.Height != Content.Height;
        if (resize) Rgb = new byte[checked(content.Width * content.Height * 3)];
        CanvasWidth = width;
        CanvasHeight = height;
        Content = content;
        return resize ? Change.Size : Change.Position;
    }

    public void Convert(NesPalette palette, ReadOnlySpan<byte> indices, byte[]? extra) =>
        palette.ToRgbRect(indices, CanvasWidth, Content, Rgb, extra);
}
