using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C2E4: the request gate ($058B), $1B/$07FF := sound, then the driver entry 00:8006
    /// (<see cref="ClassicSoundDriver.Request"/>). The request's own APU writes (e.g. $4015 := 0 then $0F of request 0,
    /// which silences every channel) go to the step's APU (<c>ClassicNmi.Apu</c>); until E4.11 they were dropped, and a
    /// stopped tune kept its last notes sounding (pause, screen changes).
    /// </summary>
    public static class ClassicSoundEffects
    {
        public static void Request(Span<byte> ram, byte sound, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.Attract & 0x40) != 0 || (cpu.Attract >= 0x80 && sound < 0x20)) return;
            cpu.Scratch[0x1B] = cpu.SoundRequest = sound;
            cpu.BankSelect = 6; // bank switch/restore shadow; caller is source bank 06
            ClassicSoundDriver.Request(ram, rom, sound, ClassicNmi.Apu);    // 00:8006
        }
    }
}
