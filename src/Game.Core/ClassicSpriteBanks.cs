using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Far call $16 (07:C344 table entry → 03:800F → 03:BED4): selects the fourth sprite
    /// CHR bank $05BB for the ball. Presentation data, ported literally because the step is
    /// compared on all RAM. Only on screen $58 = 0:
    /// <list type="bullet">
    /// <item>field state $5C bit 6 with ($5C &amp; $0F) bit 1, or with ($5C &amp; $0F) = 0 and
    /// $0559 ≠ 0: bank $11;</item>
    /// <item>otherwise by ball animation $80 (low 7 bits) against thresholds 03:BF13 (index 0 when
    /// weather effect $0466 is 1), bank from 03:BF1B; a negative entry leaves $05BB unchanged.</item>
    /// </list>
    /// The far-call wrapper's RAM effects are applied by the caller.
    /// </summary>
    public static class ClassicSpriteBanks
    {
        public static void SelectBallBank(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (cpu.Screen != 0) return;
            if ((cpu.MatchFlags & 0x40) != 0)
            {
                int script = cpu.MatchFlags & 0x0F;
                bool fixedBank = script != 0 ? (script & 0x02) != 0 : !ClassicMatchFlow.HalfContinues(ram);
                if (fixedBank) { cpu.SpriteBank(3) = 0x11; return; }
            }

            int y = 0;
            if ((cpu.WeatherEffect & 0x7F) != 0x01)
            {
                int animation = cpu.Ball.Animation & 0x7F;
                while (true)
                {
                    y++;
                    if (y > 0xFF) throw new InvalidOperationException("Ball sprite bank threshold lookup did not terminate.");
                    int threshold = Bank03(rom, 0xBF13 + y);
                    if (animation <= threshold) break;             // BEQ / BCS loop
                }
            }

            int bank = Bank03(rom, 0xBF1B + y);
            if ((bank & 0x80) != 0) return;
            cpu.SpriteBank(3) = (byte)bank;
        }

        private static byte Bank03(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));
    }
}
