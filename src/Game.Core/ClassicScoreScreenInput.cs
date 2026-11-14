using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// far $0F = <c>04:B8AB</c>, literal port: the pad router of the score screen (sub-screen 5),
    /// called by 06:BE42 with X = pad. Like 04:B4C9 but simpler:
    /// <list type="number">
    /// <item>Gate: $0650+object bit 7 clear and action $0479+object negative (no check of
    /// $0568+pad itself).</item>
    /// <item>07:FAEE gestures for the pad, then hold/press/gesture bytes into $1D..$21.</item>
    /// <item>State class 0..3 (as in B4C9) selects a rule table from 04:B9F5. With state bit 7
    /// the press byte / 2 is tested, otherwise $20 (A/B combination): bit 7 chooses 8/9/$0A by
    /// direction and state bit 3; the next two bits try rule bytes 5..6 and 7..10.</item>
    /// <item>Without a rule: actions 1/6/7/$0D by hold and gesture direction (not with state
    /// bit 7); the angle $04B0+object comes from 04:B9E5[hold &amp; $0F].</item>
    /// </list>
    /// When rule byte 6 is negative the next test (B96B) shifts that byte, not the buttons,
    /// as the original does. Contract: RAM state including $1C..$21, $2C/$2D and $43.
    /// </summary>
    public static class ClassicScoreScreenInput
    {
        /// <summary>Far $0F with X = <paramref name="pad"/>. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void Route(Span<byte> ram, int pad, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((uint)pad >= ClassicPadGestures.PadCount) throw new ArgumentOutOfRangeException(nameof(pad));
            ram[0x43] = (byte)pad;
            int obj = ram[0x568 + pad];
            if (ram[0x650 + obj] >= 0x80 || ram[0x479 + obj] < 0x80) return;
            ClassicPadGestures.Update(ram, pad, rom);                      // B8C0 JSR C07A -> FAEE
            ram[0x1D] = ram[0x04 + pad];
            ram[0x1E] = ram[0x08 + pad];
            ram[0x1F] = ram[0x56C + pad];
            ram[0x20] = ram[0x570 + pad];
            ram[0x21] = ram[0x57C + pad];
            obj = ram[0x568 + pad];
            int state = ram[0x486 + obj];
            ram[0x1C] = 0;
            if ((state & 0xB0) != 0)
            {
                ram[0x1C]++;
                if ((state & 0x80) == 0)
                {
                    ram[0x1C]++;
                    if ((state & 0x20) == 0) ram[0x1C]++;
                }
            }
            int y = (ram[0x1C] << 1) & 0xFF;
            ram[0x2C] = Bank04(rom, 0xB9F5 + y);
            ram[0x2D] = Bank04(rom, 0xB9F6 + y);
            int rules = ram[0x2C] | ram[0x2D] << 8;
            int hold = ram[0x1D];

            int? action = null;
            int a;
            if (state >= 0x80) a = ram[0x1E] >> 1;                          // B915
            else
            {
                a = ram[0x20];
                if (a >= 0x80)
                {
                    if ((hold & 0x03) != 0)
                        action = (((ram[0x4A3 + obj] >> 7) ^ hold) & 0x01) != 0 ? 0x09 : 0x0A;
                    else action = (state & 0x08) != 0 ? 0x09 : 0x08;
                }
            }
            if (action == null)
            {
                // B94F
                a = (a << 1) & 0xFF;
                if (a >= 0x80)
                {
                    int r;
                    if ((hold & 0x0C) != 0 && (r = Rule(ram, rom, rules, 5)) < 0x80) action = r;
                    else
                    {
                        r = Rule(ram, rom, rules, 6);
                        if (r < 0x80) action = r;
                        else a = r;                                          // B966 BMI with A = rule byte
                    }
                }
            }
            if (action == null)
            {
                // B96B
                a = (a << 1) & 0xFF;
                if (a >= 0x80)
                {
                    int r;
                    if ((hold & 0x0F) == 0 && (r = Rule(ram, rom, rules, 7)) < 0x80) action = r;
                    else if ((hold & 0x0C) != 0 && (r = Rule(ram, rom, rules, 8)) < 0x80) action = r;
                    else if (((obj ^ hold) & 0x01) == 0 && (r = Rule(ram, rom, rules, 9)) < 0x80) action = r;
                    else if ((r = Rule(ram, rom, rules, 10)) < 0x80) action = r;
                }
            }
            if (action is int chosen) ram[0x479 + obj] = (byte)chosen;       // B9DF
            else
            {
                // B9A8
                if (state < 0x80)
                {
                    int gesture = ram[0x21];
                    int next;
                    if ((gesture & 0x0F) == 0) next = (hold & 0x0F) == 0 ? 0x01 : 0x06;
                    else next = (gesture & 0x03) == 0 ? 0x0D : 0x07;
                    ram[0x479 + obj] = (byte)next;
                }
                ram[0x4B0 + obj] = Bank04(rom, 0xB9E5 + (hold & 0x0F));       // B9D0
            }
        }

        private static int Rule(Span<byte> ram, ClassicPrgRom rom, int rules, int index)
        {
            int address = (rules + index) & 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address >= 0x8000 && address < 0xC000) return Bank04(rom, address);
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }

        private static byte Bank04(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(4, (ushort)address));
    }
}
