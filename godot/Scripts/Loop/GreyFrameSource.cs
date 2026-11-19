using System;

namespace Kunio.Client.Loop;

/// <summary>Placeholder until the debug view (E4.4.d) and the PPU frames (E4.3.n): a plain grey picture.</summary>
public sealed class GreyFrameSource : IFrameSource
{
    public void Render(ReadOnlySpan<byte> ram, byte[] rgb) => Array.Fill(rgb, (byte)0x60);
}
