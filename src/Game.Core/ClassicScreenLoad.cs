using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:E828, the RAM effects of the full-screen loader (A = screen). The PPU output itself is
    /// presentation; what stays in RAM is ported literally:
    /// <list type="number">
    /// <item>Record 07:EA1A + 8·screen: source bank/flags $1F, stream index $20, destination
    /// 07:EA12[byte 2] in $2E/$2F, background banks $26/$27, palettes $28/$29, mirroring $2B.</item>
    /// <item>Sound 0 (07:C2E4), then 07:ECA9 (waits for the NMI, which clears $4C bit 7 and
    /// restores $4F), 07:EE71 ($4C &amp;= $7F), 07:ECC1 ($4D &amp;= $E7).</item>
    /// <item>$1F bit 6 clear (07:E8BA): the stream is in PRG bank $1F, pointer from that bank's
    /// $800F table, $2A = $FF. Bit 6 set (07:E8E6): the stream is read back through the PPU from
    /// CHR ROM with background banks $1F/$1F+2 and sprite banks $1F+4..+7 (restored afterwards),
    /// pointer 07:EB42[$20], $2A = 0.</item>
    /// <item>Decoder 07:E941/E9D2: commands $00 end, $00+n run of one byte, $40+n literal bytes,
    /// $80+n two runs of one byte, $C0+n repeated literal block (n = 0 means 256). Every PPU read
    /// stores the pointer's high byte in <b>$0415</b> (07:E9DF) — object 3's Y speed high byte; the
    /// original clobbers it this way.</item>
    /// <item>$05BC/$05BD = $26/$27, $05AC/$05AD = $28/$29, 07:ECCB ($4D |= $18), 07:EE65 ($4C |= $80).</item>
    /// </list>
    /// </summary>
    public static class ClassicScreenLoad
    {
        public static void Load(Span<byte> ram, ClassicPrgRom rom, byte screen)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ClassicNmi.ScreenLoad(ram, screen);
            int record = ((screen << 3) + Bank07(rom, 0xEA18) + (Bank07(rom, 0xEA19) << 8)) & 0xFFFF;
            ram[0x2C] = (byte)record;
            ram[0x2D] = (byte)(record >> 8);
            ram[0x1F] = Bank07(rom, record);
            ram[0x20] = Bank07(rom, record + 1);
            ram[0x26] = Bank07(rom, record + 3);
            ram[0x27] = Bank07(rom, record + 4);
            ram[0x28] = Bank07(rom, record + 5);
            ram[0x29] = Bank07(rom, record + 6);
            ram[0x2B] = Bank07(rom, record + 7);
            int y = (Bank07(rom, record + 2) << 1) & 0xFF;
            ram[0x2E] = Bank07(rom, 0xEA12 + y);
            ram[0x2F] = Bank07(rom, 0xEA13 + y);
            ClassicSoundEffects.Request(ram, 0, rom);                          // C2E4 with A = 0
            WaitForNmi(ram);                                                    // ECA9
            ram[0x4C] &= 0x7F;                                                  // EE71
            ram[0x4D] &= 0xE7;                                                  // ECC1
            if ((ram[0x1F] & 0x40) == 0) FromPrg(ram, rom);
            else FromChr(ram, rom);
            ram[0x5BC] = ram[0x26];
            ram[0x5BD] = ram[0x27];
            ram[0x5AC] = ram[0x28];
            ram[0x5AD] = ram[0x29];
            ram[0x4D] |= 0x18;                                                  // ECCB
            ram[0x4C] |= 0x80;                                                  // EE65
        }

        /// <summary>07:ECA9 including the NMI exit at 07:FBCB ($4F = 0 is restored from the stack). ECBA..ECBC write
        /// $4015 := $0F before the wait (stops a playing DMC sample; E4.11).</summary>
        internal static void WaitForNmi(Span<byte> ram)
        {
            ClassicNmi.Apu?.Store(0x4015, 0x0F);                                // ECBA..ECBC
            ClassicNmi.WaitVariant(ram);
            ram[0x4C] &= 0x7F;
        }

        // E8BA
        private static void FromPrg(Span<byte> ram, ClassicPrgRom rom)
        {
            int bank = ram[0x1F];
            ram[0x4E] = 6;                                                      // EED3
            ram[0x34] = rom.ReadByte(Source16(bank, 0x800F));
            ram[0x35] = rom.ReadByte(Source16(bank, 0x8010));
            int table = ram[0x34] | ram[0x35] << 8, y = (ram[0x20] << 1) & 0xFF;
            ram[0x2C] = CpuRead(ram, rom, bank, table + y);
            ram[0x2D] = CpuRead(ram, rom, bank, table + y + 1);
            ram[0x2A] = 0xFF;
            Decode(ram, new Source(rom, bank));
            ram[0x4E] = 6;                                                      // EED3 back
        }

        // E8E6
        private static void FromChr(Span<byte> ram, ClassicPrgRom rom)
        {
            byte s0 = ram[0x5B8], s1 = ram[0x5B9], s2 = ram[0x5BA], s3 = ram[0x5BB];
            int x = ram[0x1F];
            ram[0x5BC] = (byte)x;
            ram[0x5BD] = (byte)(x + 2);
            ram[0x5B8] = (byte)(x + 4);
            ram[0x5B9] = (byte)(x + 5);
            ram[0x5BA] = (byte)(x + 6);
            ram[0x5BB] = (byte)(x + 7);
            int y = (ram[0x20] << 1) & 0xFF;
            ram[0x2C] = Bank07(rom, 0xEB42 + y);
            ram[0x2D] = Bank07(rom, 0xEB43 + y);
            ram[0x2A] = 0;
            ram[0x4E] = 5;                                                      // EE9A
            ram[0x4E] = 1;                                                      // EE7D
            Decode(ram, new Source(rom, ram[0x5BC], ram[0x5BD], ram[0x5B8], ram[0x5B9], ram[0x5BA], ram[0x5BB]));
            ram[0x5BB] = s3;
            ram[0x5BA] = s2;
            ram[0x5B9] = s1;
            ram[0x5B8] = s0;
            ram[0x4E] = 5;                                                      // EE9A
        }

        // E941 (the $A000 write is mirroring only)
        private static void Decode(Span<byte> ram, Source s)
        {
            while (true)
            {
                int c = s.Next(ram);
                if (c == 0) return;
                int kind = c >> 6;                                              // E94D..E952 JSR EC8F
                ram[0x0C] = Bank07(s.Rom, 0xE955 + kind * 2);                   // handler left in $0C/$0D
                ram[0x0D] = Bank07(s.Rom, 0xE956 + kind * 2);
                switch (kind)
                {
                    case 0:
                    {
                        int x = c & 0x3F;
                        s.Next(ram);
                        do { s.Output(ram); x = (x - 1) & 0xFF; } while (x != 0);
                        break;
                    }
                    case 1:
                    {
                        int x = c & 0x3F;
                        do { s.Next(ram); s.Output(ram); x = (x - 1) & 0xFF; } while (x != 0);
                        break;
                    }
                    case 2:
                    {
                        ram[0x1D] = (byte)(c & 0x3F);
                        ram[0x1E] = s.Next(ram);
                        s.Next(ram);
                        int x = ram[0x1D];
                        do { s.Output(ram); x = (x - 1) & 0xFF; } while (x != 0);
                        x = ram[0x1E];
                        do { s.Output(ram); x = (x - 1) & 0xFF; } while (x != 0);
                        break;
                    }
                    default:
                    {
                        ram[0x1D] = (byte)(c & 0x3F);
                        ram[0x1E] = s.Next(ram);
                        ram[0x32] = ram[0x2C];
                        ram[0x33] = ram[0x2D];
                        do
                        {
                            int x = ram[0x1E];
                            ram[0x2C] = ram[0x32];
                            ram[0x2D] = ram[0x33];
                            do { s.Next(ram); s.Output(ram); x = (x - 1) & 0xFF; } while (x != 0);
                            ram[0x1D]--;
                        } while (ram[0x1D] != 0);
                        break;
                    }
                }
            }
        }

        /// <summary>The stream source: CPU space with PRG bank $1F (E8BA) or PPU pattern memory (E8E6).</summary>
        private readonly struct Source
        {
            private readonly ClassicPrgRom _rom;
            private readonly bool _ppu;
            private readonly int _bank, _r0, _r1, _r2, _r3, _r4, _r5;

            public ClassicPrgRom Rom => _rom;

            public Source(ClassicPrgRom rom, int bank) : this() { _rom = rom; _bank = bank; }

            public Source(ClassicPrgRom rom, int r0, int r1, int r2, int r3, int r4, int r5)
            {
                _rom = rom; _ppu = true; _bank = 0;
                _r0 = r0; _r1 = r1; _r2 = r2; _r3 = r3; _r4 = r4; _r5 = r5;
            }

            // E9D2: one byte into $1C, pointer $2C/$2D advanced.
            public byte Next(Span<byte> ram)
            {
                int p = ram[0x2C] | ram[0x2D] << 8;
                byte value;
                if (_ppu)
                {
                    ram[0x415] = ram[0x2D];                                     // E9DF
                    value = Pattern(p);
                }
                else value = CpuRead(ram, _rom, _bank, p);
                ram[0x1C] = value;
                p = (p + 1) & 0xFFFF;
                ram[0x2C] = (byte)p;
                ram[0x2D] = (byte)(p >> 8);
                return value;
            }

            // E9F9: one byte to the PPU, destination $2E/$2F advanced.
            public void Output(Span<byte> ram)
            {
                if (++ram[0x2E] == 0) ram[0x2F]++;
            }

            // MMC3 with $8000 bit 7 clear: R0/R1 2 KiB at $0000/$0800, R2..R5 1 KiB at $1000..$1C00.
            private byte Pattern(int a)
            {
                a &= 0x3FFF;
                if (a < 0x0800) return _rom.ReadChr((_r0 & 0xFE) | (a >> 10), a);
                if (a < 0x1000) return _rom.ReadChr((_r1 & 0xFE) | ((a >> 10) & 1), a);
                if (a < 0x2000)
                {
                    int slot = (a >> 10) & 3;
                    return _rom.ReadChr(slot == 0 ? _r2 : slot == 1 ? _r3 : slot == 2 ? _r4 : _r5, a);
                }
                throw new NotSupportedException($"Screen stream read from name-table/palette memory ${a:X4} is not modelled.");
            }
        }

        private static ClassicRomAddress Source16(int bank, int address) =>
            ClassicRomAddress.Physical(((bank << 1) | ((address >> 13) & 1)) & 0x0F, (ushort)address);

        private static byte CpuRead(Span<byte> ram, ClassicPrgRom rom, int bank, int address)
        {
            address &= 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address >= 0x8000 && address < 0xC000) return rom.ReadByte(Source16(bank, address));
            if (address >= 0xC000) return Bank07(rom, address);
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }

        private static byte Bank07(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }
}
