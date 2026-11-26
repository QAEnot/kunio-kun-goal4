using System;
using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// Weather sprites for the modern view (E11.h). The particles ($0100-$012F) are read only by the weather routines
    /// and the OAM, so this is presentation: Core and the hash are untouched.
    /// <list type="bullet">
    /// <item>Classic view: OAM 0-11 as the NMI wrote them.</item>
    /// <item>Wide view, precipitation (effects 2 = 07:D891 and 4 = 07:DA81): the original 12 particles, all of them
    /// (the OAM writer stops at the slots 04:8031 left free, $05E3), plus a second set of 12 run by the same ROM
    /// routines on a copy of the RAM with a shifted start. The second set covers the margins (its 256 px torus placed
    /// left and right of the original window), so the density per 256 px is the original's. The routines add $80 to
    /// X every frame (12 sprites show 24 drops at 30 Hz); both positions are drawn every frame, without flicker.</item>
    /// <item>Wide view, tornado (effect 3 = 07:DB78): particles are placed around object 13 by its 16-bit screen
    /// position, and shown while it is inside the 16:9 view (01:BBCB shows them only inside the 256 px window).</item>
    /// <item>Lightning (1) and effects 5/6: screen effects placed by the camera, OAM as written.</item>
    /// </list>
    /// </summary>
    public sealed class WideWeather
    {
        private const int Particles = 0x100, ParticlesEnd = 0x130;
        private readonly byte[] _b = new byte[ClassicRam.Size];
        private readonly byte[] _scratch = new byte[ClassicRam.Size];
        private int _bEffect;

        /// <summary>The effect the second set runs (2 or 4), 0 when none.</summary>
        public int SecondSetEffect => _bEffect;

        /// <summary>Second-set particle X (for tests).</summary>
        public byte SecondX(int i) => _b[0x100 + i];

        private int _wind = -1;

        /// <summary>At a full NMI, just before Core's weather: the wind $0140 that 07:D891 uses for the tiles it writes
        /// (the wind changes in the next step, before those tiles are shown).</summary>
        public void CaptureWind(ReadOnlySpan<byte> ram) => _wind = ram[0x140];

        /// <summary>After the full NMI's weather (Core): advance the second set by the same routine.</summary>
        public void Nmi(ReadOnlySpan<byte> ram, ClassicPrgRom rom)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int effect = ram[0x466];
            if (effect != 2 && effect != 4) { _bEffect = 0; return; }
            if (_bEffect != effect)
            {
                Start(ram, rom, effect);
                return;
            }
            ram.CopyTo(_scratch);
            Array.Copy(_b, Particles, _scratch, Particles, ParticlesEnd - Particles);
            _scratch[0x5E4] = _b[0x5E4];
            Run(_scratch, rom, effect);
            Array.Copy(_scratch, Particles, _b, Particles, ParticlesEnd - Particles);
            _b[0x5E4] = _scratch[0x5E4];
        }

        // The second set's start: effect 2 starts from its ROM tables, so it takes the first set shifted half a
        // screen in X and six particles in phase; effect 4 starts from the RNG bytes $45/$46, so it runs the
        // initialisation with other RNG bytes.
        private void Start(ReadOnlySpan<byte> ram, ClassicPrgRom rom, int effect)
        {
            ram.CopyTo(_b);
            if (effect == 2)
                for (int i = 0; i < 12; i++)
                {
                    int j = (i + 6) % 12;
                    _b[0x100 + i] = (byte)(ram[0x100 + i] + 0x80);
                    _b[0x10C + i] = ram[0x10C + j];
                    _b[0x118 + i] = ram[0x118 + j];
                }
            else
            {
                _b[0x466] = 0x84;
                _b[0x45] ^= 0x5A;
                _b[0x46] ^= 0xC3;
                ClassicWeatherC.DA81(_b);
            }
            _b[0x5E4] = (byte)(ram[0x5E4] + 0x80);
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
        public void AddParts(ReadOnlySpan<byte> ram, bool wide, int viewLeft, List<SpritePart> parts)
        {
            if (parts is null) throw new ArgumentNullException(nameof(parts));
            int effect = ram[0x466];
            if (effect == 0) return;
            if (effect == 3 && wide) { Tornado(ram, viewLeft, parts); return; }
            if (effect != 2 && effect != 4)
            {
                for (int i = 0; i < 12; i++) parts.Add(Oam(ram, i));
                return;
            }
            int wind = _wind >= 0 ? _wind : ram[0x140];
            Precipitation(ram, effect, wind, 0, parts);                         // also 4:3: all particles, no flicker
            if (wide && _bEffect == effect)
            {
                Precipitation(_b, effect, wind, -256, parts);
                Precipitation(_b, effect, wind, 256, parts);
            }
        }

        private static SpritePart Oam(ReadOnlySpan<byte> ram, int i) =>
            new SpritePart(ram[0x203 + i * 4], ram[0x200 + i * 4], ram[0x201 + i * 4], ram[0x202 + i * 4]);

        // D955-D97E (effect 2) and DB3F-DB63 (effect 4) for all twelve particles.
        private static void Precipitation(ReadOnlySpan<byte> ram, int effect, int wind, int shift, List<SpritePart> parts)
        {
            int tile = 7, attributes = 1;
            if (effect == 2)
            {                                                                   // D8C5-D8F0
                if (wind >= 3 && wind < 0x80) { tile = 0x74; attributes = 0x41; }
                else if (wind >= 0x80 && wind < 0xFE) { tile = 0x74; attributes = 1; }
                else { tile = 0x73; attributes = 1; }
            }
            for (int i = 0; i < 12; i++)
            {
                if (i >= ram[0x3AC]) continue;
                int t = effect == 2 ? (ram[0x118 + i] >= 0x80 ? tile : 0x76) : 7;
                int a = effect == 2 ? attributes : (ram[0x118 + i] & 0xC0) | 1;
                // D8F4 / DAE3 add $80 to X every frame: 12 sprites show 24 drops at 30 Hz. Both halves every frame.
                parts.Add(new SpritePart(ram[0x100 + i] + shift, ram[0x10C + i], (byte)t, (byte)a));
                parts.Add(new SpritePart(((ram[0x100 + i] + 0x80) & 0xFF) + shift, ram[0x10C + i], (byte)t, (byte)a));
            }
        }

        // DC64-DC95 with the particles around object 13 by its 16-bit screen X (01:BBCB keeps only the low byte, $013D).
        private static void Tornado(ReadOnlySpan<byte> ram, int viewLeft, List<SpritePart> parts)
        {
            int camera = ram[0xEC] | ram[0xED] << 8;
            int dx = (ram[0x314 + 13] | ram[0x327 + 13] << 8) - camera;
            int dy = (ram[0x34D + 13] | ram[0x360 + 13] << 8) - (ram[0xEE] | ram[0xEF] << 8);
            int left = viewLeft - camera;
            bool visible = dx >= left && dx < left + WideView.Width && dy >= 0 && dy < 0xF0;   // BBCB with the wide view
            if (!visible) return;
            int centre = ram[0x13D];
            for (int i = 0; i < 12; i++)
            {
                if (ram[0x10C + i] >= ram[0x56]) continue;
                int offset = (sbyte)(byte)(ram[0x100 + i] - centre);
                parts.Add(new SpritePart(dx + offset, ram[0x10C + i], 7, ram[0x124 + i] < 0x80 ? (byte)1 : (byte)0x41));
            }
        }
    }
}
