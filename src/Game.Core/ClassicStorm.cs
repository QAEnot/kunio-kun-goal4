using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Far call $1E (07:C344 table → 01:8006 → 01:B9C0): lightning and tornado, dispatched by
    /// weather effect $0466 through 01:B9E8 (bit 7 clear) or 01:B9F6 (bit 7 set, start):
    /// <list type="bullet">
    /// <item>$81 → <c>BA05</c>: start lightning (wind strength 0, timer $013F = 0, sound $45,
    /// position index $05E4 = $45 &amp; 7), then <c>BA8B</c>.</item>
    /// <item>$01 → <c>BA8B</c>: object 13 at camera + 01:BA1D/BA25[$05E4]; visibility (<c>BBCB</c>);
    /// the timer $013F counts 20 steps of flashing palettes (01:BB2D/BB35, far $1A), then the
    /// effect ends with background palette $05F4 and rain volume $03AC = $0C; the palette
    /// buffer is rebuilt (07:D0D5) on every step.</item>
    /// <item>$83 → <c>BA2E</c>: start tornado (sound $41, position from camera and $45, random
    /// X/Y speed signs from two RNG calls), then <c>BB3E</c>.</item>
    /// <item>$03 → <c>BB3E</c>: object 13 moves (far $06 = 06:9B95), bounces between Y $0030 and
    /// $0165, and ends after 255 steps or when its X high byte leaves 0..3.</item>
    /// <item>other listed entries are RTS; addresses outside the tables are rejected.</item>
    /// </list>
    /// $013D..$013F lie in the CPU stack page and are written as in the ROM. The far-call
    /// wrapper's RAM effects for $1E are applied by the caller; nested far calls ($06, $1A)
    /// apply theirs here.
    /// </summary>
    public static class ClassicStorm
    {
        private const int Effect = 0x466;
        private const int Timer = 0x13F;
        private const int W = 13;
        private const int WxLo = 0x314 + W, WxHi = 0x327 + W, WyLo = 0x34D + W, WyHi = 0x360 + W;

        public static void Update(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int effect = ram[Effect];
            if (effect == 0) return;
            int table = (effect & 0x80) == 0 ? 0xB9E8 : 0xB9F6;
            int y = ((effect & 0x7F) << 1) & 0xFF;
            ram[0x2C] = Bank01(rom, table + y);
            ram[0x2D] = Bank01(rom, table + y + 1);
            int target = ram[0x2C] | ram[0x2D] << 8;
            switch (target)
            {
                case 0xBA8A: case 0xBB3D: case 0xBBCA: case 0xBA04: case 0xBA2D: return;
                case 0xBA05: StartLightning(ram, rom); break;
                case 0xBA8B: Lightning(ram, rom); break;
                case 0xBA2E: StartTornado(ram, rom); break;
                case 0xBB3E: Tornado(ram, rom); break;
                default: throw new NotSupportedException($"Weather effect ${effect:X2} jumps to ${target:X4}, outside the dispatch tables.");
            }
        }

        /// <summary>Far $1A = 05:BDB0: sprite palettes $05AE = 1 and from the two team numbers ($052C/$052D) via 05:BDD6.</summary>
        public static void TeamPalettes(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x5AE] = 1;
            TeamRecord? left = TeamRecord.Current(0), right = TeamRecord.Current(1);   // E7.n
            int y = ((ram[0x52C] & 0x0F) << 1) & 0xFF;
            ram[0x5AF] = left?.Palette0 ?? Bank05(rom, 0xBDD6 + y);
            y = ((ram[0x52D] & 0x0F) << 1) & 0xFF;
            ram[0x5B0] = right?.Palette0 ?? Bank05(rom, 0xBDD6 + y);
            ram[0x5B1] = right?.Palette1 ?? Bank05(rom, 0xBDD7 + y);
        }

        // BA05
        private static void StartLightning(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5FD] = 0;
            ram[Timer] = 0;
            ClassicSoundEffects.Request(ram, 0x45, rom);
            ram[0x5E4] = (byte)(ram[0x45] & 0x07);
            Lightning(ram, rom);
        }

        // BA8B
        private static void Lightning(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = ram[0x5E4];
            ram[0x1C] = Bank01(rom, 0xBA1D + y);
            ram[0x1D] = Bank01(rom, 0xBA25 + y);
            AddCamera(ram, WxLo, WxHi, 0xEC, 0xED, ram[0x1C]);
            AddCamera(ram, WyLo, WyHi, 0xEE, 0xEF, ram[0x1D]);
            OnScreen(ram);
            ram[0xE6] = 1;
            ram[Timer]++;
            if (ram[Timer] >= 0x14)
            {
                CallTeamPalettes(ram, rom);
                ram[0x5AC] = ram[0x5F4];
                ram[Effect] = 0;
                ram[0x3AC] = 0x0C;
                ram[0xE6] = 0;
            }
            else
            {
                y = ram[Timer] & 0x07;
                if (Bank01(rom, 0xBB2D + y) != 0) CallTeamPalettes(ram, rom);
                else ram[0x5AE] = ram[0x5AF] = ram[0x5B0] = ram[0x5B1] = 0;
                byte background = Bank01(rom, 0xBB35 + y);
                ram[0x5AC] = background != 0 ? background : ram[0x5F4];
            }

            // BB17
            ClassicSpritePalette.BuildBuffer(ram, rom, sourceBank: 1);
            ram[0x6DB] = 0x20;
            ram[0x692] = 0;
            ram[0x6DA] = 0;
            ram[0x6D9] = 0x3F;
        }

        // BA2E
        private static void StartTornado(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicSoundEffects.Request(ram, 0x41, rom);
            ram[0x5FD] = 0;
            AddCamera(ram, WxLo, WxHi, 0xEC, 0xED, ram[0x45] & 0xBF);
            AddCamera(ram, WyLo, WyHi, 0xEE, 0xEF, ram[0x45]);
            ram[Timer] = 0;
            ram[0x3E8 + W] = 0;
            ram[0x404 + W] = 0;
            ram[0x3F6 + W] = (NesRandom.Next(ram) & 0x80) != 0 ? (byte)0x01 : (byte)0xFF;
            ram[0x412 + W] = (NesRandom.Next(ram) & 0x80) != 0 ? (byte)0x02 : (byte)0xFE;
            Tornado(ram, rom);
        }

        // BB3E
        private static void Tornado(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x06);
            ClassicMotionIntegrator.Integrate(ram, W);
            bool bounce = false;
            if (ram[WyHi] == 0x01)
            {
                if (ram[WyLo] >= 0x68) { ram[WyHi] = 0x01; ram[WyLo] = 0x65; bounce = true; }
            }
            else if (ram[WyLo] < 0x30)
            {
                ram[WyLo] = 0x32; ram[WyHi] = 0x00; bounce = true;
            }

            if (bounce)
            {
                int v = (-(ram[0x404 + W] | ram[0x412 + W] << 8)) & 0xFFFF;
                ram[0x404 + W] = (byte)v;
                ram[0x412 + W] = (byte)(v >> 8);
            }

            // BB8A
            ram[Timer]++;
            if (ram[Timer] == 0xFF || ram[WxHi] >= 0x04)                     // BMI or >= 4
            {
                ram[Effect] = 0;
                ram[0x3AC] = 0x0C;
                ram[0xE6] = 0;
                return;
            }

            OnScreen(ram);
            bool visible = ram[0x1C] != 0;
            ram[0x3AC] = visible ? (byte)0x0C : (byte)0x00;
            ram[0xE6] = visible ? (byte)0x01 : (byte)0x00;
        }

        // BBCB: $1C = 1 when object 13 is within the camera's 256x240 window; $013D/$013E = screen offsets.
        private static void OnScreen(Span<byte> ram)
        {
            bool visible = false;
            int dx = (ram[WxLo] | ram[WxHi] << 8) - (ram[0xEC] | ram[0xED] << 8);
            if ((dx & 0xFF00) == 0)
            {
                int dy = (ram[WyLo] | ram[WyHi] << 8) - (ram[0xEE] | ram[0xEF] << 8);
                ram[0x1D] = (byte)dy;
                visible = (dy & 0xFF00) == 0 && (dy & 0xFF) < 0xF0;
            }

            ram[0x1C] = visible ? (byte)1 : (byte)0;
            ram[0x13D] = (byte)(ram[WxLo] - ram[0xEC]);
            ram[0x13E] = (byte)(ram[WyLo] - ram[0xEE] - 0x08);
        }

        private static void CallTeamPalettes(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1A);
            TeamPalettes(ram, rom);
        }

        private static void AddCamera(Span<byte> ram, int lo, int hi, int cameraLo, int cameraHi, int offset)
        {
            int sum = ram[cameraLo] + offset;
            ram[lo] = (byte)sum;
            ram[hi] = (byte)(ram[cameraHi] + (sum >> 8));
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
