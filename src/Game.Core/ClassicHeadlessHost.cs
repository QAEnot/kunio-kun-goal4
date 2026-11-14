using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Host for running <see cref="ClassicMatchStep"/> without an emulator: the pads come from
    /// <see cref="Pads"/>, and the presentation leaves are skipped, because only the renderer
    /// uses what they produce (see research/notes/STEP_SCHEDULE.md):
    /// far $01/$11 (OAM, sprite flicker), far $03 (03:A995, name-table text of the field setup),
    /// 07:DE0B (background bank), 07:DE47 (graphics streaming),
    /// 07:F3A5 (HUD buffer), 07:E3D9 (field name tables after a screen change: PPU writes, $4C bit 2,
    /// scratch $1C..$20/$2C/$2D only; not read by the simulation in the event recordings). The NMI/IRQ handlers (sound driver, PPU queues) are not run.
    /// far $01 (04:8031) also empties the sprite priority list that 07:EB8C fills during the
    /// object step and 06:BECC: every path through 81B4 leaves the count $F4 = 0, except the early return
    /// while paused ($5C bit 7). That count is the only far $01 output read outside the
    /// renderer, so the host applies just that; without it EB8C would append past the list.
    /// Any other unported leaf throws <see cref="NotSupportedException"/>, so no step ever
    /// continues on a partial result.
    /// </summary>
    public sealed class ClassicHeadlessHost : IClassicStepHost
    {
        /// <summary>Raw pad bytes returned by every poll until changed.</summary>
        public byte[] Pads { get; } = new byte[ClassicPadPoll.PadCount];

        /// <summary>Number of presentation leaves skipped so far.</summary>
        public int SkippedPresentation { get; private set; }

        public static bool IsPresentation(ushort routine) =>
            routine == ClassicMatchStep.Far(0x01) || routine == ClassicMatchStep.Far(0x11) || routine == ClassicMatchStep.Far(0x03) ||
            routine == 0xDE0B || routine == 0xDE47 || routine == 0xF3A5 || routine == 0xE3D9;

        public void Leaf(ushort routine, int x, bool ported) { }

        public void Execute(ushort routine, Span<byte> ram, int x, byte a)
        {
            if (!IsPresentation(routine))
                throw new NotSupportedException(routine >= 0xFF00
                    ? $"Far call ${routine & 0xFF:X2} (X={x:X}) is not ported."
                    : $"Routine ${routine:X4} (X={x:X}, A={a:X2}{Detail(routine, ram, x)}) is not ported.");
            if (routine == ClassicMatchStep.Far(0x01) && (ram[0x5C] & 0x80) == 0) ram[0xF4] = 0;
            SkippedPresentation++;
        }

        // Movement dispatchers: name the movement number that selected the missing handler.
        private static string Detail(ushort routine, Span<byte> ram, int x) =>
            (routine == 0x802D || routine == 0x8C9D) && (uint)x < 0x13 ? $", movement ${ram[0x459 + x]:X2}" : "";

        public void ReadPads(Span<byte> pads) => Pads.CopyTo(pads);
    }
}
