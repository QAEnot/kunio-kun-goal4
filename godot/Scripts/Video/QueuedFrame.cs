using System;
using System.Collections.Generic;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Video;

internal sealed class QueuedFrame
{
    public void EnsureCapacity(int pixels)
    {
        if (Pixels.Length < pixels) Pixels = new byte[pixels];
    }

    public void CopyPixels(ref byte[] indices, bool grow)
    {
        int count = Width * Height;
        if (indices.Length < count)
        {
            if (!grow) throw new ArgumentException($"A {Width} x {Height} frame does not fit {indices.Length} indices.", nameof(indices));
            indices = new byte[count];
        }
        Buffer.BlockCopy(Pixels, 0, indices, 0, count);
    }

    // The returned buffer may be empty or from an older canvas. The next composition
    // sizes it on the producer thread, without allocating during the handoff.
    public void ExchangePixels(ref byte[] indices) => (Pixels, indices) = (indices, Pixels);

    // Never repeat old sound requests, step numbers or timestamps.
    public void CopyPicture(QueuedFrame source)
    {
        source.CopyPixels(ref Pixels, grow: true);
        CopyDetails(source);
    }

    public void CopyDetails(QueuedFrame source)
    {
        (Width, Height, Content) = (source.Width, source.Height, source.Content);
        (Field, Stadium, CameraX) = (source.Field, source.Stadium, source.CameraX);
        source.Colours.CopyTo(Colours, 0);
        Art.Clear();
        Art.AddRange(source.Art);
    }

    public byte[] Pixels = [];
    public long Step, At;
    public int Width, Height;
    public (int X, int Y, int Width, int Height) Content;
    public bool Field, Stadium;
    public (int Raw, int Shown)? CameraX;
    public readonly byte[] Colours = new byte[SpritePalettes.Bytes];       // E16.c: RGB of the indices 64-255 (T358 players)
    public readonly List<RgbPixel> Art = new();               // E27.i: own-colour pixels over the frame (canvas places)
    public readonly List<int> Writes = new();
}
