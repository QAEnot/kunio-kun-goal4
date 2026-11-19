using System;

namespace Kunio.Client.Debug;

/// <summary>
/// Development input (smoke runs and recordings): the generator of the Core tests (HeadlessMatchRunTests.SeededPads):
/// every 6 steps pads 1 and 2 get a random direction and A/B from a 32-bit LCG; no Start/Select.
/// </summary>
public sealed class AutoPads
{
    private static readonly byte[] Directions = { 0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05 };
    private static readonly byte[] Buttons = { 0x00, 0x80, 0x40, 0xC0 };
    private uint _seed;
    private long _step;

    public AutoPads(uint seed) => _seed = seed;

    /// <summary>Fills the four pad bytes for the next step.</summary>
    public void Next(Span<byte> pads)
    {
        pads[2] = pads[3] = 0;
        if (_step++ % 6 != 0) return;
        for (int port = 0; port < 2; port++)
        {
            _seed = unchecked(_seed * 1103515245 + 12345);
            int r = (int)(_seed >> 16);
            pads[port] = (byte)(Directions[r % 9] | Buttons[(r / 9) % 4]);
        }
    }
}
