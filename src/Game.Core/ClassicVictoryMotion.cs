using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// The end-of-match scene (labels from the source listing: "prepare/process victory
    /// animations"), literal ports:
    /// <list type="bullet">
    /// <item>far $2D = <c>02:B53D</c> (<see cref="Prepare"/>): objects 0..$12 hidden and reset
    /// (Y high, height, speeds, movement and facing 0, X high 1, $61 = 7); camera at ($0100, 0);
    /// the team X with the possession flag ($052B then $052A bit 0, else 0); its row 11·n of
    /// 02:B63F (n = team &amp; $0F minus its quarter) gives the sprite bank $05B8 (+1..+3; $2E instead
    /// of $37 in $05BA), sprite palettes (negative = keep) and objects 1 and 3 (face, movement,
    /// facing, X/Y low). Team type 0 takes faces from 02:B511 by the player numbers of slots X
    /// and X | $0A.</item>
    /// <item>far $2E = <c>02:B6CE</c> (<see cref="Step"/>): objects 1 and 3 by movement through
    /// 02:B6EF, then 07:EB8C. Handlers combine B282 (fresh movement), far $08 (9CC9 stop), far
    /// $26 (profile velocity), $28 (launch), $06 (integrate), $09 (flip), copying the position of
    /// object 1 or the partner (X ^ 2), and the animation scripts 02:B904 whose end handler
    /// 02:B86B picks the next movement from 02:B8B2 (bit 7: pair entries 02:B8DD/B8DE for the
    /// object and its partner, or object 1 on screen 3; bit 6: restart).</item>
    /// </list>
    /// Movement meanings (cheering, jumping) are working hypotheses.
    /// </summary>
    public static class ClassicVictoryMotion
    {
        private static readonly ClassicAnimationScript.EndHandler AnimationEnd = Next;

        private const int Movement = 0x459;

        /// <summary>far $2D = 02:B53D. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void Prepare(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            for (int x = 0x12; x >= 0; x--)
            {
                ram[0x74 + x] = 0x7F;
                ram[0x360 + x] = ram[0x399 + x] = ram[0x386 + x] = ram[0x3F6 + x] = 0;
                ram[0x404 + x] = ram[0x412 + x] = ram[0x420 + x] = ram[0x42E + x] = 0;
                ram[Movement + x] = ram[0x4A3 + x] = 0;
                ram[0x327 + x] = 1;
                ram[0x61 + x] = 7;
            }
            ram[0xEC] = ram[0xEE] = ram[0xEF] = ram[0xF0] = ram[0xF2] = ram[0xF3] = 0;
            ram[0xED] = ram[0xF1] = 1;
            int team = 0;
            for (int x = 1; x >= 0; x--)
                if ((ram[0x52A + x] & 0x01) != 0) { team = x; break; }
            if (team == 0) ram[0x5B0] = ram[0x5B1] = ram[0x5AF];
            ram[0x1F] = (byte)team;
            ram[0x1C] = (byte)(ram[0x52C + team] & 0x0F);
            ram[0x1D] = (byte)(ram[0x1C] >> 2);
            ram[0x1E] = (byte)(ram[0x1C] - ram[0x1D]);
            int y = (ram[0x1E] * 11) & 0xFF;                                    // ASL ADC ASL ASL SBC
            ram[0x5B8] = Bank02(rom, 0xB63F + y);
            int palette = Bank02(rom, 0xB640 + y);
            if (palette < 0x80) ram[0x5B0] = (byte)palette;
            palette = Bank02(rom, 0xB641 + y);
            if (palette < 0x80) ram[0x5B1] = (byte)palette;
            for (int x = 1; x < 4; x += 2, y += 4)
            {
                ram[0x55C + x] = Bank02(rom, 0xB642 + y);
                int m = Bank02(rom, 0xB643 + y);
                ram[Movement + x] = (byte)(m & 0x7F);
                ram[0x4A3 + x] = (byte)(m & 0x80);
                ram[0x314 + x] = Bank02(rom, 0xB644 + y);
                ram[0x34D + x] = Bank02(rom, 0xB645 + y);
            }
            int bank = ram[0x5B8];
            ram[0x5B9] = (byte)(bank + 1);
            ram[0x5BA] = (byte)(bank + 2);
            ram[0x5BB] = (byte)(bank + 3);
            if (((bank + 3) & 0xFF) == 0x37) ram[0x5BA] = 0x2E;
            if (ram[0x1C] != 0) return;
            int slot = ram[0x1F];
            ram[0x55D] = Bank02(rom, 0xB511 + ram[0x532 + slot]);
            ram[0x55F] = Bank02(rom, 0xB511 + ram[0x532 + (slot | 0x0A)]);
        }

        /// <summary>far $2E = 02:B6CE. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            for (int x = 1; x < 4; x += 2)
            {
                Handle(ram, x, rom);
                ClassicSpriteOrder.Append(ram, x, rom);                         // C065 -> EB8C
            }
        }

        // B6DD: JMP ($2C) through 02:B6EF.
        internal static void Handle(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = (ram[Movement + x] << 1) & 0xFF;
            ram[0x2C] = Bank02(rom, 0xB6EF + y);
            ram[0x2D] = Bank02(rom, 0xB6F0 + y);
            int handler = ram[0x2C] | ram[0x2D] << 8;
            bool fresh = ram[Movement + x] < 0x80;
            switch (handler)
            {
                case 0xB745:
                    return;
                case 0xB746:
                    if (fresh) Start(ram, x, rom);
                    Animate(ram, x, rom);
                    Far(ram, rom, 0x09, x);
                    return;
                case 0xB758:
                {
                    if (fresh) Start(ram, x, rom);
                    int other = x ^ 0x02;
                    CopyPosition(ram, x, other);
                    ram[0x74 + x] = (byte)(ram[0x74 + other] + 2);
                    return;
                }
                case 0xB774:
                    if (fresh) Start(ram, x, rom);
                    CopyPosition(ram, x, 1);
                    Animate(ram, x, rom);
                    return;
                case 0xB79B:
                    if (fresh) { Start(ram, x, rom); ram[0x496 + x] = (byte)(ram[0x4A3 + x] | 0x40); }
                    Spin(ram, x, rom);
                    return;
                case 0xB7BD:
                    if (fresh)
                    {
                        Start(ram, x, rom);
                        ram[0x496 + x] = (byte)(ram[0x4A3 + x] | 0x80);
                    }
                    else ram[0x496 + x] += 8;
                    Turn(ram, x, rom);
                    return;
                case 0xB7D3:
                    if (fresh) { Start(ram, x, rom); ram[0x496 + x] = (byte)(ram[0x4A3 + x] | 0x40); Spin(ram, x, rom); }
                    else { ram[0x496 + x] += 8; Turn(ram, x, rom); }
                    return;
                case 0xB7F8:
                    if (fresh)
                    {
                        Init(ram, x);
                        ram[0x496 + x] = (byte)(ram[0x4A3 + x] | 0x40);
                        WithParameter(ram, rom, 0x26, 4, x);
                        WithParameter(ram, rom, 0x28, 0x00, x);                 // B83B
                    }
                    Air(ram, x, rom);
                    return;
                case 0xB812:
                    if (fresh)
                    {
                        Init(ram, x);
                        ram[0x496 + x] = (byte)(ram[0x4A3 + x] | 0x40);
                        WithParameter(ram, rom, 0x26, 7, x);
                        WithParameter(ram, rom, 0x28, 0x0A, x);
                    }
                    Air(ram, x, rom);
                    return;
                case 0xB82C:
                    if (fresh)
                    {
                        Init(ram, x);
                        ClassicSoundEffects.Request(ram, 0x2B, rom);            // C002 -> C2E4
                        WithParameter(ram, rom, 0x28, 0x00, x);
                    }
                    Air(ram, x, rom);
                    return;
                default:
                    throw new NotSupportedException($"Victory movement ${ram[Movement + x] & 0x7F:X2} is outside the 02:B6EF table.");
            }
        }

        // B282 + AA3E
        private static void Start(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            Init(ram, x);
            Far(ram, rom, 0x08, x);
        }

        // B7AE
        private static void Spin(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            WithParameter(ram, rom, 0x26, 3, x);
            Far(ram, rom, 0x06, x);
            Animate(ram, x, rom);
            Far(ram, rom, 0x09, x);
        }

        // B7E1
        private static void Turn(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            WithParameter(ram, rom, 0x26, 3, x);
            Far(ram, rom, 0x06, x);
            Animate(ram, x, rom);
            ram[0x74 + x] = (byte)((ram[0x496 + x] & 0x80) | ram[0x74 + x]);
        }

        // B83E
        private static void Air(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            Far(ram, rom, 0x06, x);
            Animate(ram, x, rom);
            Far(ram, rom, 0x09, x);
            if (ram[0x399 + x] < 0x80 && (ram[0x399 + x] | ram[0x386 + x]) != 0) return;
            ram[0x373 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
            Next(ram, x, rom);
            if (ram[0x58] != 0x03) ClassicSoundEffects.Request(ram, 0x2C, rom);
        }

        // B788
        private static void CopyPosition(Span<byte> ram, int x, int from)
        {
            ram[0x314 + x] = ram[0x314 + from];
            ram[0x34D + x] = ram[0x34D + from];
            ram[0x386 + x] = ram[0x386 + from];
        }

        // B8E5: scripts 02:B904, end handler B86B.
        private static void Animate(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x30] = Bank02(rom, 0xB900);
            ram[0x31] = Bank02(rom, 0xB901);
            ram[0x32] = Bank02(rom, 0xB902);
            ram[0x33] = Bank02(rom, 0xB903);
            ClassicAnimationScript.Run(ram, x, ram[Movement + x], rom, 2, AnimationEnd);
        }

        // B86B
        private static void Next(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = ram[Movement + x] & 0x7F;
            int next = Bank02(rom, 0xB8B2 + y);
            if (next < 0x80) { Set(ram, x, next); return; }
            if ((next & 0x40) != 0) { Set(ram, x, ram[Movement + x] & 0x7F); return; }
            y = ((next & 0x3F) << 1) & 0xFF;
            ram[0x1C] = (byte)x;
            int partner = ram[0x58] == 0x03 ? 1 : x ^ 0x02;
            Set(ram, partner, Bank02(rom, 0xB8DE + y));
            Set(ram, x, Bank02(rom, 0xB8DD + y));
        }

        // B8A3
        private static void Set(Span<byte> ram, int x, int movement)
        {
            ram[Movement + x] = (byte)movement;
            ram[0x94 + x] = ram[0x87 + x] = ram[0x46C + x] = 0;
        }

        // B282
        private static void Init(Span<byte> ram, int x) => ClassicActionTransition.InitializeMovement(ram, x, ram[Movement + x]);

        private static void Far(Span<byte> ram, ClassicPrgRom rom, int id, int x) => ClassicScoreScreenMotion.Far(ram, rom, id, x);

        private static void WithParameter(Span<byte> ram, ClassicPrgRom rom, int id, byte parameter, int x) =>
            ClassicScoreScreenMotion.WithParameter(ram, rom, id, parameter, x);

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
