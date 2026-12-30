using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal 04:B850..B8A7 kickoff input routing. RAM-only contract;
    /// does not execute the requested action or advance the match.
    /// </summary>
    public static class ClassicKickoffInput
    {
        public static void Route(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            byte owner = new ClassicFieldState(ram).LastOwner;
            var editor = new ClassicFieldEditor(ram);
            var pads = new Flow.ClassicPadWindow(ram);
            if (!(pads.IsCpu(0) & pads.IsCpu(1)))
            {
                int pad = Flow.ClassicPadWindow.FirstSlot(ram, owner);
                if (pad >= 0)
                {
                    int press = pads.Presses[pad];
                    // The original leaves X as the PAD index on these branches.
                    if ((press & 0x80) != 0) { editor.SetQueuedAction(pad, 0x0A); return; }
                    if ((press & 0x40) != 0) { editor.SetQueuedAction(pad, 9); return; }
                    // Start/Select are intentionally read from P1, not owner pad.
                    // A receiver's Select must not launch the other side's kickoff.
                    int mask = ClassicStepState.Current?.Passes.RestartCall > 0 ? 0x10 : 0x30;
                    if ((pads.Presses[0] & mask) != 0) { editor.SetQueuedAction(pad, 0x0A); return; }
                    int direction = (pads.Holds[pad] >> 2) & 3;
                    // Index 3 reads the adjacent opcode byte in the original ROM.
                    editor.SetNewAngleAtOffset(owner, rom.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xB8A8 + direction))));
                    return;
                }
            }
            if ((cpu.Frame & 0x1F) != 0) return;
            cpu.Team(owner).Request = (byte)(owner | 0x12);
            editor.SetQueuedActionAtOffset(owner, 0x0A);
        }
    }
}
