using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// RAM effects of 07:C2E4 and the bank-00 sound driver entry: the ordinary
    /// initialization path (00:808B) for the 80 table entries $01..$50, and the silence
    /// path 00:8046 (8166, 809E) taken by ID 0 and $80..$FA. IDs $51..$7F read past
    /// tbl_89FD into unrelated bytes and the commands $FB..$FF are rejected.
    /// This is not APU rendering or the periodic sound driver.
    /// </summary>
    public static class ClassicSoundEffects
    {
        public static void Request(Span<byte> ram, byte sound, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x58B] & 0x40) != 0 || (ram[0x58B] >= 0x80 && sound < 0x20)) return;
            if ((sound > 0x50 && sound < 0x80) || sound >= 0xFB)
                throw new NotSupportedException($"Sound ${sound:X2}: only IDs $00..$50 and $80..$FA are ported.");
            ram[0x1B] = ram[0x7FF] = sound;
            ram[0x4E] = 6; // bank switch/restore shadow; caller is source bank 06
            ram[0x7E6] = sound;
            ram[0x7E5] &= 0x7F;
            if (sound == 0 || sound >= 0x80)
            {
                // 00:8046 -> 8166 (silence: $0700..$07E6 cleared, $07E1/$07E3/$07E4 reset) -> 809E.
                for (int a = 0x700; a <= 0x7E6; a++) ram[a] = 0;
                ram[0x7E1] = 0x8D;
                ram[0x7E3] = 0x40;
                ram[0x7E4] = 0x60;
                ram[0x7E5] |= 0x80;
                return;
            }
            int offset = (sound - 1) * 2;
            ram[0] = Read(ram, rom, 0x89FD + offset);
            ram[1] = Read(ram, rom, 0x89FE + offset);
            Initialize(ram, rom);
            ram[0x7E5] |= 0x80;
        }

        private static void Initialize(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[3] = 0x80;
            byte header = Stream(ram, rom, 0);
            int y = 1;
            if (header >= 0x80)
            {
                ram[0x700] = ram[0x7E6];
                ram[0x706] = ram[0x705] = 0xFF;
                ram[0x7E5] = (byte)((ram[0x7E5] | 2) & 0xBF);
            }
            else
            {
                ram[2] = header;
                int track = Stream(ram, rom, y);
                if (track >= 0x80)
                {
                    ram[0x702] = Stream(ram, rom, ++y);
                    ram[0x703] = ram[0x7E6];
                    ram[0x7E5] |= 0x20;
                    track = Stream(ram, rom, ++y);
                }
                for (int budget = 0; track < 0x80; budget++)
                {
                    if (budget >= 256) throw new InvalidOperationException("Sound priority stream did not terminate.");
                    if (ram[2] < ram[(0x703 + track) & 0x7FF]) return;
                    // 80E0..80E2: INY, INY, BNE tests the index before the loop's own INY at 80D3.
                    y = (y + 2) & 0xFF;
                    if (y == 0) return;
                    y = (y + 1) & 0xFF;
                    track = Stream(ram, rom, y);
                }
            }
            y = Stream(ram, rom, 1) >= 0x80 ? 3 : 1;
            for (int budget = 0; budget < 256; budget++)
            {
                int track = Stream(ram, rom, y);
                if (track >= 0x80) return;
                if (track >= 4)
                {
                    if (track != 8)
                    {
                        ram[(0x703 + track) & 0x7FF] = ram[2];
                        if (ram[2] != 0) SetEffectChannel(ram, track);
                        else ResetToneChannel(ram, track);
                    }
                    else ram[(0x70C + track) & 0x7FF] = 0x80;
                }
                else
                {
                    if (track != 3)
                    {
                        ram[(0x7B3 + track) & 0x7FF] = 0x1E; ram[(0x7BC + track) & 0x7FF] = 0x96;
                        ram[(0x79E + track) & 0x7FF] = 0xFA; ram[(0x7A2 + track) & 0x7FF] = 0;
                        SetEffectChannel(ram, track);
                    }
                }
                ram[(0x754 + track) & 0x7FF] = ram[(0x75D + track) & 0x7FF] = 0;
                ram[(0x730 + track) & 0x7FF] = ram[(0x715 + track) & 0x7FF] = 1;
                y = (y + 1) & 0xFF; ram[(0x71E + track) & 0x7FF] = Stream(ram, rom, y);
                y = (y + 1) & 0xFF; ram[(0x727 + track) & 0x7FF] = Stream(ram, rom, y);
                y = (y + 1) & 0xFF;
                if (y == 0) return;
            }
            throw new InvalidOperationException("Sound initialization stream did not terminate.");
        }

        // Channel indices come from ROM stream bytes; indexed stores past $07FF wrap through the
        // internal-RAM mirror at $0800, exactly as the 6502 absolute,X store does.
        private static void SetEffectChannel(Span<byte> ram, int track)
        {
            ram[(0x781 + track) & 0x7FF] = ram[3]; ram[(0x742 + track) & 0x7FF] = 0;
            ram[(0x70C + track) & 0x7FF] = 0x80;
        }
        private static void ResetToneChannel(Span<byte> ram, int track)
        {
            ram[(0x79E + track) & 0x7FF] = 0xFA; ram[(0x7A2 + track) & 0x7FF] = 0;
            SetEffectChannel(ram, track);
        }
        /// <summary>LDA ($00),Y: the pointer is re-read on every access because wrapped channel stores can overwrite it.</summary>
        private static byte Stream(Span<byte> ram, ClassicPrgRom rom, int y) => Read(ram, rom, (ram[0] | ram[1] << 8) + y);

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address)
        {
            address &= 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address < 0x8000) throw new NotSupportedException("Sound lookup reached hardware or PRG RAM.");
            return rom.ReadByte(ClassicRomAddress.Source(address >= 0xC000 ? 7 : 0, (ushort)address));
        }
    }
}
