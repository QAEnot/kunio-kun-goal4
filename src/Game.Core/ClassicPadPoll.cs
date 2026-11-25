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
    /// re-polls once per frame until another pad 3 Select press, then clears $51. A host gives one set of pads per
    /// step, so the freeze spans steps: <see cref="FreezeFrame"/> is one pass of the loop and
    /// <see cref="ClassicStepState.Pad3Freeze"/> carries "inside the loop" to the next step (E4.10).</item>
    /// </list>
    /// A pad byte is the 8 bits in read order: A, B, Select, Start, Up, Down, Left, Right (bit 7..0).
    /// The host supplies one stable value per poll, so the agreement loop ends after its first
    /// comparison; the bytes it pushes are on the stack page and are not modelled.
    /// </summary>
    /// <summary>
    /// What a logic step leaves besides RAM. On the console the pad 3 freeze (07:CEA0) is a CPU position inside a loop
    /// rather than a RAM value, so a step that ends inside it says so here. Part of a match snapshot
    /// (<see cref="ClassicMatch.SaveState"/>).
    /// </summary>
    public sealed class ClassicStepState
    {
        /// <summary>The next step continues the 07:CEA0 loop instead of starting at 07:C478.</summary>
        public bool Pad3Freeze { get; set; }
    }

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

        /// <summary>07:CEA0 as one loop: for hosts whose <see cref="IClassicStepHost.ReadPads"/> returns the next frame's
        /// pads on every call (tests). Every pass is <see cref="FreezeFrame"/>.</summary>
        public static void DebugFreeze(Span<byte> ram, IClassicStepHost host)
        {
            ClassicRam.Validate(ram);
            if (host is null) throw new ArgumentNullException(nameof(host));
            if ((ram[0x0A] & 0x20) == 0) return;
            while (!FreezeFrame(ram, host)) { }
        }

        /// <summary>
        /// One pass of the 07:CEA0 loop: CEA6..CEAC wait for the NMI (one frame: the frame sink, weather and sound driver
        /// as at any wait), CEAE polls the pads (07:EDCD), CEB1..CEB5 test pad 3's new Select press. Returns true when it
        /// is there; then CEB7..CEB9 clear $51 and the step goes on at 07:C482.
        /// </summary>
        public static bool FreezeFrame(Span<byte> ram, IClassicStepHost host)
        {
            ClassicRam.Validate(ram);
            if (host is null) throw new ArgumentNullException(nameof(host));
            ClassicNmi.Frame(ram);
            Span<byte> pads = stackalloc byte[PadCount];
            host.ReadPads(pads);
            Poll(ram, pads);
            if ((ram[0x0A] & 0x20) == 0) return false;
            ram[0x51] = 0;
            return true;
        }
    }
}
