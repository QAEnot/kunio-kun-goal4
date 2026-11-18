using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C2E4: the request gate ($058B), $1B/$07FF := sound, then the driver entry 00:8006
    /// (<see cref="ClassicSoundDriver.Request"/>). The APU writes of the request are not kept here.
    /// </summary>
    public static class ClassicSoundEffects
    {
        public static void Request(Span<byte> ram, byte sound, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x58B] & 0x40) != 0 || (ram[0x58B] >= 0x80 && sound < 0x20)) return;
            ram[0x1B] = ram[0x7FF] = sound;
            ram[0x4E] = 6; // bank switch/restore shadow; caller is source bank 06
            ClassicSoundDriver.Request(ram, rom, sound);                    // 00:8006
        }
    }
}
