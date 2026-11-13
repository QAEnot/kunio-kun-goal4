using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Pad poll, literal ports:
    /// <list type="bullet">
    /// <item><c>07:EDCD</c>: reads all four pads through 07:EE06 until two consecutive reads
    /// agree. Pads 1/2 come from bit 0 of $4016/$4017 into $08/$09, pads 3/4 from bit 1 into
    /// $0C/$0D (copied to $0A/$0B). Then for each pad: hold $04+i = raw, press $08+i = raw
    /// &amp; ~previous hold. $0C/$0D keep the raw pads 3/4.</item>
    /// <item><c>07:CEA0</c>: while pad 3 has a new Select press ($0A bit 5) the game freezes and
    /// re-polls once per frame until another pad 3 Select press, then clears $51.</item>
    /// </list>
    /// A pad byte is the 8 bits in read order: A, B, Select, Start, Up, Down, Left, Right (bit 7..0).
    /// The host supplies one stable value per poll, so the agreement loop ends after its first
    /// comparison; the bytes it pushes are on the stack page and are not modelled.
    /// </summary>
    public static class ClassicPadPoll
    {
        public const int PadCount = 4;

        /// <summary>07:EDCD with the four raw pad bytes.</summary>
        public static void Poll(Span<byte> ram, ReadOnlySpan<byte> pads)
        {
            ClassicRam.Validate(ram);
            if (pads.Length != PadCount) throw new ArgumentException("Four pad bytes are required.", nameof(pads));
            ram[0x08] = pads[0]; ram[0x09] = pads[1];
            ram[0x0C] = pads[2]; ram[0x0D] = pads[3];
            ram[0x0A] = pads[2]; ram[0x0B] = pads[3];
            for (int i = PadCount - 1; i >= 0; i--)
            {
                byte raw = ram[0x08 + i];
                ram[0x08 + i] = (byte)((raw ^ ram[0x04 + i]) & raw);
                ram[0x04 + i] = raw;
            }
        }

        /// <summary>07:CEA0. The host supplies the pads once per frozen frame.</summary>
        public static void DebugFreeze(Span<byte> ram, IClassicStepHost host)
        {
            ClassicRam.Validate(ram);
            if (host is null) throw new ArgumentNullException(nameof(host));
            if ((ram[0x0A] & 0x20) == 0) return;
            Span<byte> pads = stackalloc byte[PadCount];
            do
            {
                host.ReadPads(pads);
                Poll(ram, pads);
            } while ((ram[0x0A] & 0x20) == 0);
            ram[0x51] = 0;
        }
    }
}
