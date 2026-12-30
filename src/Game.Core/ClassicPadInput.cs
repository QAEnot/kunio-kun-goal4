using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Raised when the original routine would never return. The Classic ROM
    /// contains such a path in the pad router (see <see cref="ClassicPadRouter"/>);
    /// on hardware the game would freeze. Callers must treat it as a fault.
    /// </summary>
    public sealed class ClassicRomHangException : InvalidOperationException
    {
        public ClassicRomHangException(string location)
            : base($"The original code enters an endless loop at {location}.") => Location = location;

        public string Location { get; }
    }

    /// <summary>
    /// Literal port of the pad gesture helper 07:FAEE..FBA8 (file 0x1FAFE..0x1FBB8),
    /// called with X = pad index from 04:B4E0. Uses the Classic RAM layout:
    /// <list type="bullet">
    /// <item>$0004+pad — held buttons (input), $0008+pad — newly pressed buttons (input);</item>
    /// <item>$056C/$0570+pad — combined A/B state and its rising edges;</item>
    /// <item>$0574/$0578+pad — first A/B button waiting for a partner and its frame counter;</item>
    /// <item>$057C/$0580/$0584+pad — repeated direction press detection.</item>
    /// </list>
    /// Thresholds are read from the ROM: 07:FBA9 (A/B window) and 07:FBAA
    /// (repeat window). Gameplay names are working hypotheses from the listing.
    /// Contract: RAM state. Scratch byte $001C is part of it (the original leaves it modified).
    /// </summary>
    public static class ClassicPadGestures
    {
        public const int PadCount = ClassicPadPoll.PadCount;

        private static readonly ClassicRomAddress PairWindow = ClassicRomAddress.Source(7, 0xFBA9);
        private static readonly ClassicRomAddress RepeatWindow = ClassicRomAddress.Source(7, 0xFBAA);

        public static void Update(Span<byte> ram, int pad, ClassicPrgRom rom) => Update(ram, pad, rom, -1);

        // A custom move consumed this poll. Record the held combo (FAEE/FB19), with no new
        // edge or pending partner. Otherwise keeping A+B down triggers a jump on exit.
        internal static void Consume(Span<byte> ram, int pad, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var pads = new Flow.ClassicPadWindow(ram);
            int held = pads.Holds[pad];
            pads.ActionHolds[pad] = (held & 0xC0) == 0 ? (byte)0 :
                (byte)((held >> 1) | ((held & 0xC0) == 0xC0 ? 0x80 : 0));
            pads.ActionEdges[pad] = pads.PendingButtons[pad] = pads.PendingFrameCounts[pad] = 0;
            Repeat(pads, pad, ref cpu.Scratch[0x1C], rom);
        }

        /// <summary>E32.g: <see cref="Update(Span{byte}, int, ClassicPrgRom)"/> with the A/B partner window
        /// <paramref name="pairWindow"/> frames instead of the ROM byte 07:FBA9 (2); a negative value reads the ROM. The input assist of
        /// <see cref="Flow.SkillRule.Hack"/> passes <see cref="Flow.T358Skills.PairWindow"/>.</summary>
        public static void Update(Span<byte> ram, int pad, ClassicPrgRom rom, int pairWindow)
        {
            var cpu = ClassicImage.From(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var pads = new Flow.ClassicPadWindow(ram);
            if ((uint)pad >= PadCount) throw new ArgumentOutOfRangeException(nameof(pad));
            ref byte scratch = ref cpu.Scratch[0x1C];

            // FAEE: LDA hold,X / LSR / STA $1C / AND #$E0 / BNE FB19
            int a = pads.Holds[pad] >> 1;
            scratch = (byte)a;
            a &= 0xE0;
            if (a != 0)
            {
                // FB19: ASL / ASL / AND hold,X / BPL FB36
                a = ((a << 2) & 0xFF) & pads.Holds[pad];
                if ((a & 0x80) == 0)
                    PartnerWait(pads, pad, ref scratch, pairWindow < 0 ? rom.ReadByte(PairWindow) : pairWindow);
                else
                {
                    scratch |= 0x80;
                    StoreCombined(pads, pad, scratch);
                }
            }
            else if (pads.PendingButtons[pad] == 0)
            {
                // FB09: clear the four combination bytes.
                pads.PendingButtons[pad] = 0;
                pads.PendingFrameCounts[pad] = 0;
                pads.ActionHolds[pad] = 0;
                pads.ActionEdges[pad] = 0;
            }
            else
            {
                // FAF8: release a pending button.
                scratch = pads.PendingButtons[pad];
                pads.PendingButtons[pad] = 0;
                StoreCombined(pads, pad, scratch);
            }

            Repeat(pads, pad, ref scratch, rom); // FB15: JSR FB5F / RTS
        }

        // FB36: one of A/B is held; wait for the partner up to the ROM window.
        private static void PartnerWait(Flow.ClassicPadWindow pads, int pad, ref byte scratch, int window)
        {
            ref byte pending = ref pads.PendingButtons[pad];
            ref byte frames = ref pads.PendingFrameCounts[pad];
            if ((scratch & pending) == 0)
            {
                // FB52
                pending = scratch;
                frames = 0;
                return;
            }

            frames = unchecked((byte)(frames + 1));
            if (frames < window) return;

            scratch &= pending;
            StoreCombined(pads, pad, scratch);
        }

        // FB26: EOR $056C,X / AND $1C / STA $0570,X / LDA $1C / STA $056C,X / JMP FB15
        private static void StoreCombined(Flow.ClassicPadWindow pads, int pad, byte combined)
        {
            pads.ActionEdges[pad] = (byte)((combined ^ pads.ActionHolds[pad]) & combined);
            pads.ActionHolds[pad] = combined;
        }

        // FB5F..FBA8
        private static void Repeat(Flow.ClassicPadWindow pads, int pad, ref byte scratch, ClassicPrgRom rom)
        {
            ref byte repeated = ref pads.RepeatedDirections[pad];
            ref byte frames = ref pads.RepeatFrameCounts[pad];
            repeated = 0;
            int direction = pads.Presses[pad] & 0x0F;
            if (direction == 0)
            {
                // FB9B: INC $0584,X, saturate at $7F once bit 7 is set.
                frames = unchecked((byte)(frames + 1));
                if ((frames & 0x80) != 0) frames = 0x7F;
                return;
            }

            ref byte previous = ref pads.PreviousDirections[pad];
            scratch = (byte)direction;
            direction &= previous;
            if (direction != 0)
            {
                scratch = (byte)direction;
                if (frames < rom.ReadByte(RepeatWindow))
                {
                    repeated = (byte)((repeated & 0xF0) | scratch);
                    return;
                }
            }

            // FB89
            frames = 0;
            previous = (byte)((previous & 0xF0) | scratch);
        }
    }

    /// <summary>Shared Classic RAM checks.</summary>
    internal static class ClassicRam
    {
        public const int Size = 0x800;

        public static void Validate(Span<byte> ram)
        {
            if (ram.Length != Size)
                throw new ArgumentException("Classic CPU RAM must contain 2048 bytes.", nameof(ram));
        }
    }
}
