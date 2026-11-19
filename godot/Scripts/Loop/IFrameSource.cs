using System;

namespace Kunio.Client.Loop;

/// <summary>Turns the match RAM into a 256×240 RGB picture (<paramref name="rgb"/> = 256·240·3 bytes, row-major).</summary>
public interface IFrameSource
{
    void Render(ReadOnlySpan<byte> ram, byte[] rgb);
}
