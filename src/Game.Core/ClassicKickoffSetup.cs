using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C326 → 00:BB13, literal port: the line-up before a kickoff, called by the field setup
    /// 07:CF93 (sub-screen 0). Order as in the ROM:
    /// <list type="number">
    /// <item>Controlled objects $0568..$056B from 00:BDB9 (row chosen by the top bits of $57,
    /// $5D entries); sprite banks $05B8 = 8, $05BB = 9; team byte $052D |= 00:BEF6[$052D &amp; $0F].</item>
    /// <item>far $1A (05:BDB0: sprite palettes $05AE..$05B1) and far $19 (05:BD38: sprite banks
    /// $05B9/$05BA and the face bytes $055C..$0567 from the player numbers $0532..$053D).</item>
    /// <item>When neither $052A nor $052B has bit 0, $052B++. Formation pointers $2C/$2D and
    /// $2E/$2F from 00:BDE8[($055B, possession)]; $2B = $052A; ball HP/timers cleared; $59 = 1 and
    /// $5C = $20 (formation ≠ 0) or 1.</item>
    /// <item>Movements $0459+$0E.. from 00:BDE3 with $61+X = 3 for Y = 0..$5D.</item>
    /// <item>In the $57 bit-5 mode (the score-screen series): the $05CC counter decides an early
    /// result ($59 = 9) or the controlled objects; the team bit 7 is copied into the control bytes
    /// $0650+X; $068E = 0, $068F = random (07:EE35); pointer $2E = 00:BDF8; clock reset.</item>
    /// <item>Objects 0..$0C: action/angle $FF, $61 and movement from 00:BDC9/00:BDD6, animation
    /// $7F, state, speeds, gravity and fractions 0, facing (odd objects left unless bit 5), and the
    /// position: even objects at $0200 − entry, odd objects (and every object in bit-5 mode) at
    /// $0200 + entry from the formation tables.</item>
    /// <item>Camera $05F6 = $30, followed object $03AD = $0C (or $4C), camera X from 00:BDA7,
    /// Y = $48; pad bytes $056C..$0587 cleared.</item>
    /// </list>
    /// Gameplay names (formation, possession, the bit-5 series) are working hypotheses. The bank
    /// register shadow $4E ends at 6 (07:EED3); $F6 holds far $19's table byte.
    /// </summary>
    public static class ClassicKickoffSetup
    {
        // E25.ag: extend the saved restart selector (0 kickoff, 1..3 free kicks).
        // C893 clears it on release. A single penalty never enters the $57 shootout mode.
        public const byte PenaltyRestart = 4;

        /// <summary>07:C326 with bank 06 mapped by the caller.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ram[0x568] = ram[0x569] = ram[0x56A] = ram[0x56B] = 0xFF;
            int y = 0, top = ram[0x57] & 0xF0;
            while (top != 0 && top < 0x80) { y += 4; top = (top << 1) & 0xFF; }  // BB2B
            for (int x = 0; ; )
            {
                ram[0x568 + x] = Bank00(rom, 0xBDB9 + y);
                y++; x++;
                if (x >= ram[0x5D]) break;
            }
            ram[0x5B8] = 8;
            ram[0x5BB] = 9;
            ram[0x52D] |= TeamRecord.Current(1)?.KickoffFlag ?? Bank00(rom, 0xBEF6 + (ram[0x52D] & 0x0F));   // E7.i
            Palettes(ram, rom);                                                 // far $1A
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1A);
            Faces(ram, rom);                                                    // far $19
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x19);
            if (((ram[0x52A] | ram[0x52B]) & 0x01) == 0) ram[0x52B]++;
            bool penalty = ram[0x55B] == PenaltyRestart && ClassicStepState.Current?.Rules?.Netplay == true;
            int formation = penalty ? 0 : ram[0x55B]; // leave the other field players at midfield
            y = ((((formation << 1) | ram[0x52A]) << 1) & 0xFF);
            ram[0x2C] = Bank00(rom, 0xBDE8 + y);
            ram[0x2D] = Bank00(rom, 0xBDE9 + y);
            y = ((((formation << 1) | ram[0x52B]) << 1) & 0xFF);
            ram[0x2E] = Bank00(rom, 0xBDE8 + y);
            ram[0x2F] = Bank00(rom, 0xBDE9 + y);
            ram[0x2B] = ram[0x52A];
            ram[0x4F0] = ram[0x4C9] = ram[0x525] = ram[0x50D] = 0;
            if (ram[0x55B] != 0) { ram[0x5C] = 0x20; ram[0x59] = 1; }
            else { ram[0x59] = 1; ram[0x5C] = 1; }
            for (int i = 0, x = 0x0E; ; i++, x++)                               // BBBE, Y <= $5D
            {
                ram[0x459 + x] = Bank00(rom, 0xBDE3 + i);
                ram[(0x61 + x) & 0x7FF] = 3;
                if (i + 1 > ram[0x5D]) break;
            }
            // BBD1: X >= $0F here, so no further movements are cleared.
            if ((ram[0x57] & 0x20) != 0)
            {
                ClassicStepState? state = ClassicStepState.Current;
                if (state?.Rules is { } rules) Flow.Penalties.Setup(ram, rules, state);
                else Series(ram);
            }
            Objects(ram, rom);
            if (penalty) PlacePenalty(ram, rom);
            Camera(ram, rom, penalty);
            Flow.HumanSetup.AfterSetup(ram);                                    // E6.d: a match with humans keeps its controllers
        }

        // BBE7..BCA7
        private static void Series(Span<byte> ram)
        {
            if (ram[0x5CC] >= 0x0A && (ram[0x5CC] & 0x01) == 0)
            {
                ram[0x52A] = ram[0x52B] = 0;
                if (ram[0x52F] != ram[0x52E])
                {
                    ram[0x52A + (ram[0x52F] > ram[0x52E] ? 1 : 0)] = 1;          // BCC skips the INY
                    ram[0x59] = 9;
                    ram[0x57] &= 0xDF;
                    ram[0x5CC] = 0;
                    return;
                }
                int c = ram[0x5CC] & 0x0F;                                      // BC1C
                if (c >= 0x0A) c = 0;
                ram[0x5CC] = (byte)(c | 0x80);
            }
            // BC2C
            bool viaSecond = ram[0x57] >= 0x80 && (ram[0x5CC] & 0x01) != 0;
            bool assign;
            if (viaSecond) assign = ram[0x569] >= 0x80;
            else
            {
                int y = ram[0x5CC] & 0x01;
                ram[0x568 + y] = (byte)(ram[0x5CC] & 0x0F);
                y = (ram[0x5CC] & 0x01 ^ 0x01) | 0x02;
                assign = ram[0x568 + y] >= 0x80;
            }
            if (assign)
            {
                int y = (ram[0x5CC] & 0x01) ^ 0x01;                             // BC5B
                ram[0x568 + y] = (byte)(y | 0x0A);
            }
            for (int x = 0x0B; x >= 0; x--)                                     // BC68
            {
                ram[0x1C] = (byte)(ram[0x52C + (x & 1)] & 0x80);
                ram[0x650 + x] = (byte)((ram[0x650 + x] & 0x7F) | ram[0x1C]);
            }
            ram[0x68E] = 0;
            ram[0x68F] = NesRandom.Next(ram);
            ram[0x2E] = 0xFA;                                                   // 00:BDF8 = .word BDFA
            ram[0x2F] = 0xBD;
            ram[0x559] = ram[0x5BE] = ram[0x5C0] = ram[0x5C1] = 0;
            ram[0x5BF] = 8;
        }

        // BCAA..BD54
        private static void Objects(Span<byte> ram, ClassicPrgRom rom)
        {
            bool series = (ram[0x57] & 0x20) != 0;
            int left = ram[0x2C] | ram[0x2D] << 8, right = ram[0x2E] | ram[0x2F] << 8;
            for (int x = 0; x < 0x0D; x++)
            {
                ram[0x4B0 + x] = ram[0x479 + x] = 0xFF;
                ram[0x61 + x] = Bank00(rom, 0xBDC9 + x);
                ram[0x459 + x] = Bank00(rom, 0xBDD6 + x);
                ram[0x74 + x] = 0x7F;
                ram[0x486 + x] = 0;
                ram[0x3F6 + x] = ram[0x3E8 + x] = ram[0x412 + x] = ram[0x404 + x] = 0;
                ram[0x42E + x] = ram[0x420 + x] = ram[0x44A + x] = ram[0x43C + x] = 0;
                ram[0x301 + x] = ram[0x33A + x] = ram[0x373 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
                ram[0x4A3 + x] = series ? (byte)0 : (byte)((x & 1) << 7);       // TXA ROR ROR AND #$80
                int y = (x & 0xFE) << 1;
                if ((x & 1) == 0 && !series)
                {
                    bool carry = true;
                    ram[0x314 + x] = (byte)ClassicCpuSpace.Sbc(0x00, Read(ram, rom, left + y), ref carry);
                    ram[0x327 + x] = (byte)ClassicCpuSpace.Sbc(0x02, Read(ram, rom, left + y + 1), ref carry);
                    ram[0x34D + x] = Read(ram, rom, left + y + 2);
                    ram[0x360 + x] = Read(ram, rom, left + y + 3);
                }
                else
                {
                    bool carry = false;
                    ram[0x314 + x] = (byte)ClassicCpuSpace.Adc(0x00, Read(ram, rom, right + y), ref carry);
                    ram[0x327 + x] = (byte)ClassicCpuSpace.Adc(0x02, Read(ram, rom, right + y + 1), ref carry);
                    ram[0x34D + x] = Read(ram, rom, right + y + 2);
                    ram[0x360 + x] = Read(ram, rom, right + y + 3);
                }
            }
            if (series && ClassicStepState.Current?.Rules != null) Flow.Penalties.Spot(ram);
        }

        /// <summary>A single penalty goes to the first human in formation order (keeper last),
        /// or the usual free-kick taker on an AI side. $052A bit 0 marks the defending left side.</summary>
        public static int PenaltyKicker(ReadOnlySpan<byte> ram, Flow.HumanControl? humans)
        {
            int side = ram[0x52A] & 1;
            if (humans != null)
                for (int i = side; i < 12; i += 2)
                {
                    int h = humans.HumanOf(i);
                    if (h != 0 && !humans.IsPrimePad(h)) return i;
                }
            return side;
        }

        // Use the shootout's first kicker, defending keeper and ball (00:BDFA), mirrored for the left goal.
        private static void PlacePenalty(Span<byte> ram, ClassicPrgRom rom)
        {
            int kicker = PenaltyKicker(ram, ClassicStepState.Current?.Humans);
            int defending = (kicker & 1) ^ 1;
            Place(ram, rom, kicker, 0, defending);
            Place(ram, rom, 10 + defending, 5, defending);
            Place(ram, rom, 12, 6, defending);
        }

        private static void Place(Span<byte> ram, ClassicPrgRom rom, int obj, int row, int defending)
        {
            int at = 0xBDFA + 4 * row;
            int offset = Bank00(rom, at) | Bank00(rom, at + 1) << 8;
            int x = defending == 0 ? 0x200 - offset : 0x200 + offset;
            ram[0x314 + obj] = (byte)x;
            ram[0x327 + obj] = (byte)(x >> 8);
            ram[0x34D + obj] = Bank00(rom, at + 2);
            ram[0x360 + obj] = Bank00(rom, at + 3);
        }

        // BD57..BDA6
        private static void Camera(Span<byte> ram, ClassicPrgRom rom, bool penalty)
        {
            ram[0x5F6] = 0x30;
            ram[0x3AD] = 0x0C;
            int y = ((penalty ? 3 : ram[0x55B]) << 2) & 0xFF; // central free-kick camera at the same end
            if ((ram[0x2B] & 0x01) != 0) y += 2;
            if ((ram[0x57] & 0x20) != 0) { ram[0x3AD] = 0x4C; y = 0x10; }
            for (int x = 0; x < 2; x++, y++)
                ram[0xEC + x] = ram[0xF0 + x] = Bank00(rom, 0xBDA7 + (y & 0xFF));
            ram[0xEE] = ram[0xF2] = 0x48;
            ram[0xEF] = ram[0xF3] = 0;
            ram.Slice(0x56C, 0x1C).Clear();
        }

        // 05:BDB0
        internal static void Palettes(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5AE] = 1;
            TeamRecord? left = TeamRecord.Current(0), right = TeamRecord.Current(1);   // E7.n
            ram[0x5AF] = left?.Palette0 ?? Bank05(rom, 0xBDD6 + ((ram[0x52C] & 0x0F) << 1));
            int y = (ram[0x52D] & 0x0F) << 1;
            ram[0x5B0] = right?.Palette0 ?? Bank05(rom, 0xBDD6 + y);
            ram[0x5B1] = right?.Palette1 ?? Bank05(rom, 0xBDD7 + y);
        }

        // 05:BD38
        internal static void Faces(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x1C] = 0;
            ram[0x1D] = 1;
            if ((ram[0x52D] & 0x03) == 0) { ram[0x1C] = 1; ram[0x1D] = 0; }
            ram[0x5B9] = Bank05(rom, 0xBDF7 + ((ram[0x52C + ram[0x1D]] & 0x0F) << 1));
            ram[0x5BA] = Bank05(rom, 0xBDF6 + ((ram[0x52C + ram[0x1C]] & 0x0F) << 1));
            int y = (ram[0x1C] << 1) & 0xFF;
            if ((ram[0x52C] & 0x03) == 0) y = 4;
            ram[0x2C] = Bank05(rom, 0xBE16 + y);
            ram[0x2D] = Bank05(rom, 0xBE17 + y);
            y = (ram[0x1D] << 1) & 0xFF;
            if ((ram[0x52D] & 0x03) == 0) y = 4;
            ram[0x2E] = Bank05(rom, 0xBE16 + y);
            ram[0x2F] = Bank05(rom, 0xBE17 + y);
            int a = ram[0x2C] | ram[0x2D] << 8, b = ram[0x2E] | ram[0x2F] << 8;
            for (int x = 0; x < 0x0C; x += 2)
            {
                ram[0x55C + x] = Read(ram, rom, a + ram[0x532 + x], 5);
                ram[0x55D + x] = Read(ram, rom, b + ram[0x533 + x], 5);
            }
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank = 0)
        {
            address &= 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address >= 0x8000 && address < 0xC000) return rom.ReadByte(ClassicRomAddress.Source(bank, (ushort)address));
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }

        private static byte Bank00(ClassicPrgRom rom, int address) => Read(default, rom, address, 0);
        private static byte Bank05(ClassicPrgRom rom, int address) => Read(default, rom, address, 5);
    }
}
