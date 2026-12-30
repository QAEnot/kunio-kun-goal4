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
        private const int W = 13;

        public static void Update(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int effect = cpu.WeatherEffect;
            if (effect == 0) return;
            int table = (effect & 0x80) == 0 ? 0xB9E8 : 0xB9F6;
            int y = ((effect & 0x7F) << 1) & 0xFF;
            cpu.Scratch[0x2C] = Bank01(rom, table + y);
            cpu.Scratch[0x2D] = Bank01(rom, table + y + 1);
            int target = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.SpritePalette(0) = 1;
            TeamRecord? left = TeamRecord.Current(0), right = TeamRecord.Current(1);   // E7.n
            int y = ((cpu.Team(0).Identity & 0x0F) << 1) & 0xFF;
            cpu.SpritePalette(1) = left?.Palette0 ?? Bank05(rom, 0xBDD6 + y);
            y = ((cpu.Team(1).Identity & 0x0F) << 1) & 0xFF;
            cpu.SpritePalette(2) = right?.Palette0 ?? Bank05(rom, 0xBDD6 + y);
            cpu.SpritePalette(3) = right?.Palette1 ?? Bank05(rom, 0xBDD7 + y);
        }

        // BA05
        private static void StartLightning(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.WindStrength = 0;
            cpu.WeatherTimer = 0;
            ClassicSoundEffects.Request(ram, 0x45, rom);
            cpu.StormIndex = (byte)(cpu.RandomLow & 0x07);
            Lightning(ram, rom);
        }

        // BA8B
        private static void Lightning(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = cpu.StormIndex;
            cpu.Scratch[0x1C] = Bank01(rom, 0xBA1D + y);
            cpu.Scratch[0x1D] = Bank01(rom, 0xBA25 + y);
            cpu.Slot(W).XWord.Write(cpu.Camera.ScrollX + cpu.Scratch[0x1C]);
            cpu.Slot(W).YWord.Write(cpu.Camera.ScrollY + cpu.Scratch[0x1D]);
            OnScreen(ram);
            cpu.Slot(13).Visibility = 1;
            cpu.WeatherTimer++;
            if (cpu.WeatherTimer >= 0x14)
            {
                CallTeamPalettes(ram, rom);
                cpu.BackgroundPalette(0) = cpu.FieldColor;
                cpu.WeatherEffect = 0;
                cpu.Rain = 0x0C;
                cpu.Slot(13).Visibility = 0;
            }
            else
            {
                y = cpu.WeatherTimer & 0x07;
                if (Bank01(rom, 0xBB2D + y) != 0) CallTeamPalettes(ram, rom);
                else cpu.SpritePalette(0) = cpu.SpritePalette(1) = cpu.SpritePalette(2) = cpu.SpritePalette(3) = 0;
                byte background = Bank01(rom, 0xBB35 + y);
                cpu.BackgroundPalette(0) = background != 0 ? background : cpu.FieldColor;
            }

            // BB17
            ClassicSpritePalette.BuildBuffer(ram, rom, sourceBank: 1);
            cpu.PaletteCount = 0x20;
            cpu.PaletteControl = 0;
            cpu.PaletteAddressLow = 0;
            cpu.PaletteAddressHigh = 0x3F;
        }

        // BA2E
        private static void StartTornado(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicSoundEffects.Request(ram, 0x41, rom);
            cpu.WindStrength = 0;
            cpu.Slot(W).XWord.Write(cpu.Camera.ScrollX + (cpu.RandomLow & 0xBF));
            cpu.Slot(W).YWord.Write(cpu.Camera.ScrollY + cpu.RandomLow);
            cpu.WeatherTimer = 0;
            cpu.Slot(W).VelocityXLow = 0;
            cpu.Slot(W).VelocityYLow = 0;
            cpu.Slot(W).VelocityXHigh = (NesRandom.Next(ram) & 0x80) != 0 ? (byte)0x01 : (byte)0xFF;
            cpu.Slot(W).VelocityYHigh = (NesRandom.Next(ram) & 0x80) != 0 ? (byte)0x02 : (byte)0xFE;
            Tornado(ram, rom);
        }

        // BB3E
        private static void Tornado(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x06);
            ClassicMotionIntegrator.Integrate(ram, W);
            bool bounce = false;
            if (cpu.Slot(13).YHigh == 0x01)
            {
                if (cpu.Slot(13).YLow >= 0x68) { cpu.Slot(13).YHigh = 0x01; cpu.Slot(13).YLow = 0x65; bounce = true; }
            }
            else if (cpu.Slot(13).YLow < 0x30)
            {
                cpu.Slot(13).YLow = 0x32; cpu.Slot(13).YHigh = 0x00; bounce = true;
            }

            if (bounce)
            {
                int v = (-(cpu.Slot(W).VelocityY)) & 0xFFFF;
                cpu.Slot(W).VelocityYLow = (byte)v;
                cpu.Slot(W).VelocityYHigh = (byte)(v >> 8);
            }

            // BB8A
            cpu.WeatherTimer++;
            if (cpu.WeatherTimer == 0xFF || cpu.Slot(13).XHigh >= 0x04)                     // BMI or >= 4
            {
                cpu.WeatherEffect = 0;
                cpu.Rain = 0x0C;
                cpu.Slot(13).Visibility = 0;
                return;
            }

            OnScreen(ram);
            bool visible = cpu.Scratch[0x1C] != 0;
            cpu.Rain = visible ? (byte)0x0C : (byte)0x00;
            cpu.Slot(13).Visibility = visible ? (byte)0x01 : (byte)0x00;
        }

        // BBCB: $1C = 1 when object 13 is within the camera's 256x240 window; $013D/$013E = screen offsets.
        private static void OnScreen(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            bool visible = false;
            int dx = (cpu.Slot(13).X) - (cpu.Camera.ScrollX);
            if ((dx & 0xFF00) == 0)
            {
                int dy = (cpu.Slot(13).Y) - (cpu.Camera.ScrollY);
                cpu.Scratch[0x1D] = (byte)dy;
                visible = (dy & 0xFF00) == 0 && (dy & 0xFF) < 0xF0;
            }

            cpu.Scratch[0x1C] = visible ? (byte)1 : (byte)0;
            cpu.WeatherScreenX = (byte)(cpu.Slot(13).XLow - cpu.Camera.ScrollXLow);
            cpu.WeatherScreenY = (byte)(cpu.Slot(13).YLow - cpu.Camera.ScrollYLow - 0x08);
        }

        private static void CallTeamPalettes(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1A);
            TeamPalettes(ram, rom);
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
