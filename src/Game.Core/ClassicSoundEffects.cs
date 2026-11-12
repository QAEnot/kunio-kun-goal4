using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// RAM effects of 07:C2E4 and bank-00 sound initialization for IDs $20..$22.
    /// This is not APU rendering or the periodic sound driver.
    /// </summary>
    public static class ClassicSoundEffects
    {
        public static void Request(Span<byte> ram, byte sound, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x58B] & 0x40) != 0 || (ram[0x58B] >= 0x80 && sound < 0x20)) return;
            if (sound < 0x20 || sound > 0x22)
                throw new NotSupportedException("Only sound initialization IDs $20..$22 are ported.");
            ram[0x1B] = ram[0x7FF] = sound;
            ram[0x4E] = 6; // bank switch/restore shadow; caller is source bank 06
            ram[0x7E6] = sound;
            ram[0x7E5] &= 0x7F;
            int offset = (sound - 1) * 2;
            ram[0] = Read(ram, rom, 0x89FD + offset);
            ram[1] = Read(ram, rom, 0x89FE + offset);
            Initialize(ram, rom);
            ram[0x7E5] |= 0x80;
        }

        private static void Initialize(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[3] = 0x80;
            int pointer = ram[0] | ram[1] << 8;
            byte header = Read(ram, rom, pointer);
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
                int track = Read(ram, rom, pointer + y);
                if (track >= 0x80)
                {
                    ram[0x702] = Read(ram, rom, pointer + ++y);
                    ram[0x703] = ram[0x7E6];
                    ram[0x7E5] |= 0x20;
                    track = Read(ram, rom, pointer + ++y);
                }
                for (int budget = 0; track < 0x80; budget++)
                {
                    if (budget >= 256) throw new InvalidOperationException("Sound priority stream did not terminate.");
                    if (ram[2] < ram[0x703 + track]) return;
                    y = (y + 3) & 0xFF;
                    if (y == 0) return;
                    track = Read(ram, rom, pointer + y);
                }
            }
            y = Read(ram, rom, pointer + 1) >= 0x80 ? 3 : 1;
            for (int budget = 0; budget < 256; budget++)
            {
                int track = Read(ram, rom, pointer + y);
                if (track >= 0x80) return;
                if (track >= 4)
                {
                    if (track != 8)
                    {
                        ram[0x703 + track] = ram[2];
                        if (ram[2] != 0) SetEffectChannel(ram, track);
                        else ResetToneChannel(ram, track);
                    }
                    else ram[0x70C + track] = 0x80;
                }
                else
                {
                    if (track != 3)
                    {
                        ram[0x7B3 + track] = 0x1E; ram[0x7BC + track] = 0x96;
                        ram[0x79E + track] = 0xFA; ram[0x7A2 + track] = 0;
                        SetEffectChannel(ram, track);
                    }
                }
                ram[0x754 + track] = ram[0x75D + track] = 0;
                ram[0x730 + track] = ram[0x715 + track] = 1;
                y = (y + 1) & 0xFF; ram[0x71E + track] = Read(ram, rom, pointer + y);
                y = (y + 1) & 0xFF; ram[0x727 + track] = Read(ram, rom, pointer + y);
                y = (y + 1) & 0xFF;
                if (y == 0) return;
            }
            throw new InvalidOperationException("Sound initialization stream did not terminate.");
        }

        private static void SetEffectChannel(Span<byte> ram, int track)
        {
            ram[0x781 + track] = ram[3]; ram[0x742 + track] = 0;
            ram[0x70C + track] = 0x80;
        }
        private static void ResetToneChannel(Span<byte> ram, int track)
        {
            ram[0x79E + track] = 0xFA; ram[0x7A2 + track] = 0;
            SetEffectChannel(ram, track);
        }
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address)
        {
            address &= 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address < 0x8000) throw new NotSupportedException("Sound lookup reached hardware or PRG RAM.");
            return rom.ReadByte(ClassicRomAddress.Source(address >= 0xC000 ? 7 : 0, (ushort)address));
        }
    }
}
