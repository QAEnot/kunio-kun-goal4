using System;
using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// Weather sprites for the modern view (E11.h). The particles ($0100-$012F) are read only by the weather routines
    /// and the OAM, so this is presentation: Core and the hash are untouched.
    /// <list type="bullet">
    /// <item>Classic tornado, lightning and effects 5/6 use OAM 0-11 as the last full NMI wrote them.</item>
    /// <item>Wide view, precipitation (effects 2 = 07:D891 and 4 = 07:DA81): the original 12 particles, all of them
    /// (the OAM writer stops at the slots 04:8031 left free, $05E3), plus a second set of 12 run by the same ROM
    /// routines on a copy of the RAM with a shifted start. The second set covers the margins (its 256 px torus placed
    /// left and right of the original window), so the density per 256 px is the original's. The routines add $80 to
    /// X every frame (12 sprites show 24 drops at 30 Hz); both positions are drawn every frame, without flicker.</item>
    /// <item>Wide view, tornado (effect 3 = 07:DB78): particles are placed around object 13 by its 16-bit screen
    /// position, and shown while it is inside the 16:9 view (01:BBCB shows them only inside the 256 px window).</item>
    /// </list>
    /// </summary>
    public sealed class WideWeather
    {
        private readonly byte[] _b = new byte[ClassicRam.Size];
        private readonly byte[] _scratch = new byte[ClassicRam.Size];
        private int _bEffect;

        /// <summary>The effect the second set runs (2 or 4), 0 when none.</summary>
        public int SecondSetEffect => _bEffect;

        /// <summary>Second-set particle X (for tests).</summary>
        public byte SecondX(int i) => new ClassicImageReader(_b).ParticleX(i);

        private int _wind = -1;
        private readonly byte[] _weatherOam = new byte[12 * 4];
        private int _savedEffect;

        // 04:8031 fills OAM from the end. In crowded scenes even slots 0-11 can become object
        // parts before the first NMI displays the weather written at the end of the previous step.
        internal void BeforeSpriteBuild(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicImageReader(ram);
            int effect = image.WeatherEffect;
            _savedEffect = effect == 1 || effect == 3 || effect == 5 || effect == 6 ? effect : 0;
            if (_savedEffect != 0) new ClassicMatchState(ram).WeatherOam.CopyTo(_weatherOam);
        }

        /// <summary>At a full NMI, just before Core's weather: the wind $0140 that 07:D891 uses for the tiles it writes
        /// (the wind changes in the next step, before those tiles are shown).</summary>
        public void CaptureWind(ReadOnlySpan<byte> ram) => _wind = new ClassicImageReader(ram).WeatherWorkLow;

        internal void BeforeWeatherUpdate(ReadOnlySpan<byte> ram)
        {
            CaptureWind(ram);
            _savedEffect = 0; // 07:FCAF will now write fresh weather slots for the next frame.
        }

        /// <summary>After the full NMI's weather (Core): advance the second set by the same routine.</summary>
        public void Nmi(ReadOnlySpan<byte> ram, ClassicPrgRom rom)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var image = new ClassicImageReader(ram);
            int effect = image.WeatherEffect;
            if (effect != 2 && effect != 4) { _bEffect = 0; return; }
            if (_bEffect != effect)
            {
                Start(ram, rom, effect);
                return;
            }
            ram.CopyTo(_scratch);
            new ClassicMatchState(_b).CopyParticlesTo(_scratch);
            Run(_scratch, rom, effect);
            new ClassicMatchState(_scratch).CopyParticlesTo(_b);
        }

        // The second set's start: effect 2 starts from its ROM tables, so it takes the first set shifted half a
        // screen in X and six particles in phase; effect 4 starts from the RNG bytes $45/$46, so it runs the
        // initialisation with other RNG bytes.
        private void Start(ReadOnlySpan<byte> ram, ClassicPrgRom rom, int effect)
        {
            ram.CopyTo(_b);
            var image = new ClassicImageReader(ram);
            var second = new ClassicImage(_b);
            if (effect == 2)
                for (int i = 0; i < 12; i++)
                {
                    int j = (i + 6) % 12;
                    second.ParticleX(i) = (byte)(image.ParticleX(i) + 0x80);
                    second.ParticleY(i) = image.ParticleY(j);
                    second.ParticlePhase(i) = image.ParticlePhase(j);
                }
            else
            {
                second.WeatherEffect = 0x84;
                second.RandomLow ^= 0x5A;
                second.RandomHigh ^= 0xC3;
                ClassicWeatherC.DA81(_b);
            }
            second.StormIndex = (byte)(image.StormIndex + 0x80);
            _bEffect = effect;
        }

        private static void Run(Span<byte> ram, ClassicPrgRom rom, int effect)
        {
            if (effect == 2) ClassicWeatherA.D891(ram, rom);
            else ClassicWeatherC.DA81(ram);
        }

        /// <summary>
        /// Adds the weather parts (highest priority first) in OAM screen X, relative to the scroll $EC: the caller shifts
        /// them by $EC − view left as the other sprites.
        /// </summary>
        public void AddParts(ReadOnlySpan<byte> ram, bool wide, int viewLeft, List<SpritePart> parts) =>
            AddParts(ram, wide ? ClassicViewRule.Wide : ClassicViewRule.Classic, viewLeft, new ClassicMatchState(ram).CameraY, parts);

        /// <summary>
        /// As above for any view rule; <paramref name="viewTop"/> is the view's top field line (E19.e: Fill reaches above
        /// the camera). Part Y stays relative to the camera's top ($EE), so parts above it have negative Y.
        /// <list type="bullet">
        /// <item>Wide: the first set at 0 and the second at ±256 (E11.h).</item>
        /// <item>Fill (640 × 256): the two sets alternate like a checkerboard over 256 px columns and rows of the
        /// particles' vertical period (07:DB0D wraps effect 4 at Y $B2; effect 2 falls 4 lines a frame for at most 45
        /// frames, D92E/D908, so Y 0..176 and a period of 180), for every column and row the view touches.</item>
        /// <item>Tornado: shown while object 13 is inside the view; under Fill its particles are placed by the object's
        /// 16-bit screen Y as well.</item>
        /// </list>
        /// </summary>
        public void AddParts(ReadOnlySpan<byte> ram, ClassicViewRule rule, int viewLeft, int viewTop, List<SpritePart> parts)
        {
            if (parts is null) throw new ArgumentNullException(nameof(parts));
            var image = new ClassicImageReader(ram);
            int effect = image.WeatherEffect;
            // Bit 7 requests initialisation by the upcoming NMI. No particles belong to this effect yet.
            if (effect == 0 || effect >= 0x80) return;
            if (effect == 3 && rule != ClassicViewRule.Classic) { Tornado(ram, rule, viewLeft, viewTop, parts); return; }
            if (effect != 2 && effect != 4)
            {
                ReadOnlySpan<byte> slots = _savedEffect == effect ? _weatherOam : new ClassicMatchState(ram).WeatherOam;
                for (int i = 0; i < slots.Length; i += 4)
                    parts.Add(new SpritePart(slots[i + 3], slots[i], slots[i + 1], slots[i + 2]));
                return;
            }
            int wind = _wind >= 0 ? _wind : image.WeatherWorkLow;
            bool second = _bEffect == effect;
            if (rule == ClassicViewRule.Fill)
            {
                int camera = image.Camera.ScrollX, cameraY = image.Camera.ScrollY;
                int x0 = viewLeft - camera, x1 = x0 + FillView.Width, y0 = viewTop - cameraY, y1 = y0 + FillView.Height;
                int period = effect == 4 ? 0xB2 : 180;
                for (int row = FloorDiv(y0 - 8, period); row <= FloorDiv(y1 - 1, period); row++)
                    for (int column = FloorDiv(x0 - 8, 256); column <= FloorDiv(x1 - 1, 256); column++)
                    {
                        bool first = ((column + row) & 1) == 0;
                        if (first) Precipitation(ram, effect, wind, column * 256, row * period, parts);
                        else if (second) Precipitation(_b, effect, wind, column * 256, row * period, parts);
                    }
                return;
            }
            Precipitation(ram, effect, wind, 0, 0, parts);                      // also 4:3: all particles, no flicker
            if (rule == ClassicViewRule.Wide && second)
            {
                Precipitation(_b, effect, wind, -256, 0, parts);
                Precipitation(_b, effect, wind, 256, 0, parts);
            }
        }

        private static int FloorDiv(int value, int divisor) => value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

        // D955-D97E (effect 2) and DB3F-DB63 (effect 4) for all twelve particles.
        private static void Precipitation(ReadOnlySpan<byte> ram, int effect, int wind, int shift, int shiftY, List<SpritePart> parts)
        {
            var image = new ClassicImageReader(ram);
            int tile = 7, attributes = 1;
            if (effect == 2)
            {                                                                   // D8C5-D8F0
                if (wind >= 3 && wind < 0x80) { tile = 0x74; attributes = 0x41; }
                else if (wind >= 0x80 && wind < 0xFE) { tile = 0x74; attributes = 1; }
                else { tile = 0x73; attributes = 1; }
            }
            for (int i = 0; i < 12; i++)
            {
                if (i >= image.Rain) continue;
                int t = effect == 2 ? (image.ParticlePhase(i) >= 0x80 ? tile : 0x76) : 7;
                int a = effect == 2 ? attributes : (image.ParticlePhase(i) & 0xC0) | 1;
                // D8F4 / DAE3 add $80 to X every frame: 12 sprites show 24 drops at 30 Hz. Both halves every frame.
                parts.Add(new SpritePart(image.ParticleX(i) + shift, image.ParticleY(i) + shiftY, (byte)t, (byte)a));
                parts.Add(new SpritePart(((image.ParticleX(i) + 0x80) & 0xFF) + shift, image.ParticleY(i) + shiftY, (byte)t, (byte)a));
            }
        }

        // DC64-DC95 with the particles around object 13 by its 16-bit screen X (01:BBCB keeps only the low byte, $013D);
        // under Fill also by its 16-bit screen Y ($013E = screen Y − 8, low byte).
        private static void Tornado(ReadOnlySpan<byte> ram, ClassicViewRule rule, int viewLeft, int viewTop, List<SpritePart> parts)
        {
            var image = new ClassicImageReader(ram);
            int camera = image.Camera.ScrollX, cameraY = image.Camera.ScrollY;
            int dx = image.Slot(13).X - camera;
            int dy = image.Slot(13).Y - cameraY;
            int left = viewLeft - camera;
            bool fill = rule == ClassicViewRule.Fill;
            int width = fill ? FillView.Width : WideView.Width;
            int top = fill ? viewTop - cameraY : 0, bottom = fill ? top + FillView.Height : 0xF0;
            bool visible = dx >= left && dx < left + width && dy >= top && dy < bottom;   // BBCB with the modern view
            if (!visible) return;
            int centre = image.WeatherScreenX;
            for (int i = 0; i < 12; i++)
            {
                if (!fill && image.ParticleY(i) >= image.FixedHudLine) continue;
                int offset = (sbyte)(byte)(image.ParticleX(i) - centre);
                int y = fill ? dy - 8 + (sbyte)(byte)(image.ParticleY(i) - image.WeatherScreenY) : image.ParticleY(i);
                parts.Add(new SpritePart(dx + offset, y, 7, image.ParticleSpeed(i) < 0x80 ? (byte)1 : (byte)0x41));
            }
        }
    }
}
