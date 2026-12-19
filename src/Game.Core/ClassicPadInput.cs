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
        public const int PadCount = 4;

        private static readonly ClassicRomAddress PairWindow = ClassicRomAddress.Source(7, 0xFBA9);
        private static readonly ClassicRomAddress RepeatWindow = ClassicRomAddress.Source(7, 0xFBAA);

        public static void Update(Span<byte> ram, int pad, ClassicPrgRom rom) => Update(ram, pad, rom, -1);

        // A custom move consumed this poll. Record the held combo (FAEE/FB19), with no new
        // edge or pending partner. Otherwise keeping A+B down triggers a jump on exit.
        internal static void Consume(Span<byte> ram, int pad, ClassicPrgRom rom)
        {
            int held = ram[0x04 + pad];
            ram[0x56C + pad] = (held & 0xC0) == 0 ? (byte)0 :
                (byte)((held >> 1) | ((held & 0xC0) == 0xC0 ? 0x80 : 0));
            ram[0x570 + pad] = ram[0x574 + pad] = ram[0x578 + pad] = 0;
            Repeat(ram, pad, rom);
        }

        /// <summary>E32.g: <see cref="Update(Span{byte}, int, ClassicPrgRom)"/> with the A/B partner window
        /// <paramref name="pairWindow"/> frames instead of the ROM byte 07:FBA9 (2); a negative value reads the ROM. The input assist of
        /// <see cref="Flow.SkillRule.Hack"/> passes <see cref="Flow.T358Skills.PairWindow"/>.</summary>
        public static void Update(Span<byte> ram, int pad, ClassicPrgRom rom, int pairWindow)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ClassicRam.Validate(ram);
            if ((uint)pad >= PadCount) throw new ArgumentOutOfRangeException(nameof(pad));
            int x = pad;

            // FAEE: LDA hold,X / LSR / STA $1C / AND #$E0 / BNE FB19
            int a = ram[0x04 + x] >> 1;
            ram[0x1C] = (byte)a;
            a &= 0xE0;
            if (a != 0)
            {
                // FB19: ASL / ASL / AND hold,X / BPL FB36
                a = ((a << 2) & 0xFF) & ram[0x04 + x];
                if ((a & 0x80) == 0)
                {
                    PartnerWait(ram, x, rom, pairWindow < 0 ? rom.ReadByte(PairWindow) : pairWindow);
                    return;
                }

                ram[0x1C] = (byte)(ram[0x1C] | 0x80);
                StoreCombined(ram, x, ram[0x1C], rom);
                return;
            }

            // FAF8: LDA $0574,X / BEQ FB09
            a = ram[0x574 + x];
            if (a == 0)
            {
                // FB09: clear the four combination bytes.
                ram[0x574 + x] = 0;
                ram[0x578 + x] = 0;
                ram[0x56C + x] = 0;
                ram[0x570 + x] = 0;
                Repeat(ram, x, rom);
                return;
            }

            ram[0x1C] = (byte)a;
            ram[0x574 + x] = 0;
            StoreCombined(ram, x, ram[0x1C], rom);
        }

        // FB36: one of A/B is held; wait for the partner up to the ROM window.
        private static void PartnerWait(Span<byte> ram, int x, ClassicPrgRom rom, int window)
        {
            int a = ram[0x1C] & ram[0x574 + x];
            if (a == 0)
            {
                // FB52
                ram[0x574 + x] = ram[0x1C];
                ram[0x578 + x] = 0;
                Repeat(ram, x, rom);
                return;
            }

            ram[0x578 + x] = unchecked((byte)(ram[0x578 + x] + 1));
            if (ram[0x578 + x] < window)
            {
                Repeat(ram, x, rom);
                return;
            }

            ram[0x1C] = (byte)(ram[0x574 + x] & ram[0x1C]);
            StoreCombined(ram, x, ram[0x1C], rom);
        }

        // FB26: EOR $056C,X / AND $1C / STA $0570,X / LDA $1C / STA $056C,X / JMP FB15
        private static void StoreCombined(Span<byte> ram, int x, int a, ClassicPrgRom rom)
        {
            ram[0x570 + x] = (byte)((a ^ ram[0x56C + x]) & ram[0x1C]);
            ram[0x56C + x] = ram[0x1C];
            Repeat(ram, x, rom); // FB15: JSR FB5F / RTS
        }

        // FB5F..FBA8
        private static void Repeat(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x57C + x] = 0;
            int a = ram[0x08 + x] & 0x0F;
            if (a == 0)
            {
                // FB9B: INC $0584,X, saturate at $7F once bit 7 is set.
                ram[0x584 + x] = unchecked((byte)(ram[0x584 + x] + 1));
                if ((ram[0x584 + x] & 0x80) != 0) ram[0x584 + x] = 0x7F;
                return;
            }

            ram[0x1C] = (byte)a;
            a &= ram[0x580 + x];
            if (a != 0)
            {
                ram[0x1C] = (byte)a;
                if (ram[0x584 + x] < rom.ReadByte(RepeatWindow))
                {
                    ram[0x57C + x] = (byte)((ram[0x57C + x] & 0xF0) | ram[0x1C]);
                    return;
                }
            }

            // FB89
            ram[0x584 + x] = 0;
            ram[0x580 + x] = (byte)((ram[0x580 + x] & 0xF0) | ram[0x1C]);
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
