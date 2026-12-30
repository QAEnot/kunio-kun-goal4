using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// The kits of one match (E20.c, design E20.a §2): by side, not by team, so a team playing itself can wear two kits. Four kits
    /// (side 0 field players, side 0 keeper, side 1 field players, side 1 keeper) and the name each side chose (display only).
    /// <para>Wire form (<see cref="Write"/>, <see cref="Read"/>): 4 kits × 8 roles (<see cref="KitRole"/> order) × 4 bytes = 128 bytes:
    /// kind (0 default, 1 NES, 2 RGB), then NES index, 0, 0 / r, g, b / 0, 0, 0. Then per side: length 0-16 and the name's ASCII
    /// (<c>a-z 0-9 -</c>; empty: the default kit). Colours travel, not only names: every client draws these colours even without the
    /// kit file. Presentation only: not in the gameplay hash, not in <c>MatchConfig</c>.</para>
    /// </summary>
    public sealed class MatchKits
    {
        public const int KitBytes = Kit.Roles * 4, ColourBytes = 4 * KitBytes, MaxNameLength = 16;

        private readonly Kit[] _kits;
        private readonly string[] _names;

        public MatchKits(Kit field0, Kit keeper0, Kit field1, Kit keeper1, string name0 = "", string name1 = "")
        {
            _kits = new[] { field0 ?? throw new ArgumentNullException(nameof(field0)), keeper0 ?? throw new ArgumentNullException(nameof(keeper0)),
                field1 ?? throw new ArgumentNullException(nameof(field1)), keeper1 ?? throw new ArgumentNullException(nameof(keeper1)) };
            if (!IsName(name0)) throw new ArgumentException("A kit name is 0-16 characters a-z, 0-9 or '-'.", nameof(name0));
            if (!IsName(name1)) throw new ArgumentException("A kit name is 0-16 characters a-z, 0-9 or '-'.", nameof(name1));
            _names = new[] { name0, name1 };
        }

        /// <summary>Every kit the original's.</summary>
        public static MatchKits Original { get; } = new MatchKits(Kit.Original, Kit.Original, Kit.Original, Kit.Original);

        /// <summary>The kit of side <paramref name="side"/> (0 or 1), field players or keeper.</summary>
        public Kit For(int side, bool keeper) => _kits[Side(side) * 2 + (keeper ? 1 : 0)];

        /// <summary>The name side <paramref name="side"/> chose ("" = the default kit).</summary>
        public string Name(int side) => _names[Side(side)];

        /// <summary>These kits with side <paramref name="side"/>'s replaced.</summary>
        public MatchKits WithSide(int side, Kit field, Kit keeper, string name) => Side(side) == 0
            ? new MatchKits(field, keeper, _kits[2], _kits[3], name, _names[1])
            : new MatchKits(_kits[0], _kits[1], field, keeper, _names[0], name);

        /// <summary>Bytes of the wire form.</summary>
        public int ByteCount => ColourBytes + 2 + _names[0].Length + _names[1].Length;

        public byte[] ToBytes()
        {
            var bytes = new byte[ByteCount];
            Write(bytes);
            return bytes;
        }

        public void Write(Span<byte> target)
        {
            if (target.Length < ByteCount) throw new ArgumentException($"The match kits are {ByteCount} bytes.", nameof(target));
            int at = 0;
            foreach (Kit kit in _kits)
                for (int r = 0; r < Kit.Roles; r++, at += 4)
                {
                    KitColour c = kit[(KitRole)r];
                    target[at] = (byte)(c.IsDefault ? 0 : c.IsNes ? 1 : 2);
                    target[at + 1] = c.IsNes ? c.NesIndex : c.R;
                    target[at + 2] = c.IsRgb ? c.G : (byte)0;
                    target[at + 3] = c.IsRgb ? c.B : (byte)0;
                }
            foreach (string name in _names)
            {
                target[at++] = (byte)name.Length;
                foreach (char ch in name) target[at++] = (byte)ch;
            }
        }

        /// <summary>Reads the wire form; rejects anything <see cref="Write"/> cannot produce (<see cref="FormatException"/>).
        /// <paramref name="length"/>: the bytes it took.</summary>
        public static MatchKits Read(ReadOnlySpan<byte> source, out int length)
        {
            if (source.Length < ColourBytes + 2) throw new FormatException("Match kits are at least 130 bytes.");
            var kits = new Kit[4];
            int at = 0;
            for (int k = 0; k < 4; k++)
            {
                Kit kit = Kit.Original;
                for (int r = 0; r < Kit.Roles; r++, at += 4)
                {
                    byte kind = source[at], a = source[at + 1], b = source[at + 2], c = source[at + 3];
                    KitColour colour = kind switch
                    {
                        0 when a == 0 && b == 0 && c == 0 => KitColour.Default,
                        1 when a < 0x40 && b == 0 && c == 0 => KitColour.Nes(a),
                        2 => KitColour.Rgb(a, b, c),
                        _ => throw new FormatException($"Kit {k} role {(KitRole)r}: not a kit colour ({kind:X2} {a:X2} {b:X2} {c:X2})."),
                    };
                    if (!colour.IsDefault) kit = kit.With((KitRole)r, colour);
                }
                kits[k] = kit;
            }
            var names = new string[2];
            for (int s = 0; s < 2; s++)
            {
                if (at >= source.Length) throw new FormatException("The match kits end before the names.");
                int n = source[at++];
                if (n > MaxNameLength || at + n > source.Length) throw new FormatException($"Side {s}: a kit name of {n} bytes.");
                var chars = new char[n];
                for (int i = 0; i < n; i++) chars[i] = (char)source[at + i];
                names[s] = new string(chars);
                if (!IsName(names[s])) throw new FormatException($"Side {s}: '{names[s]}' is not a kit name.");
                at += n;
            }
            length = at;
            return new MatchKits(kits[0], kits[1], kits[2], kits[3], names[0], names[1]);
        }

        /// <summary>0-16 characters a-z, 0-9 or '-' (empty: the default kit).</summary>
        public static bool IsName(string? name)
        {
            if (name is null || name.Length > MaxNameLength) return false;
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) return false;
            return true;
        }

        private static int Side(int side) => side == 0 || side == 1 ? side : throw new ArgumentOutOfRangeException(nameof(side));
    }

    /// <summary>
    /// The clash rule of a match's kits (E20.c, design E20.a §3, developer 2026-12-08: the guest side changes). Two field kits clash when
    /// <list type="bullet">
    /// <item>both shirts are the original's: only when both sides have the same sprite palette (the same team, or teams the tables give
    /// one palette): the original's colours are what the game has always shown, and in the classic ROM every team's shirt is $30
    /// (the sides differ by outline and skin);</item>
    /// <item>otherwise: the shirts' RGB (an original shirt resolved through 05:BDD6 and 07:D1B7, colour 2) differ by less than
    /// <see cref="Threshold"/> in every channel.</item>
    /// </list>
    /// On a clash the guest side (side 1) takes its first kit (in the given order) that does not clash, else its kit darkened (shirt and
    /// shorts at 5/8, their shades following). Deterministic: every peer computes the same result.
    /// </summary>
    public static class KitClash
    {
        public const int Threshold = 48;

        /// <summary>The original's sprite palette number of a team (new modes' numbering): 05:BDB0 loads palette 1 (side 0) and 2
        /// (side 1) with <c>05:BDD6[2 × (team id &amp; $0F)]</c>.</summary>
        public static byte PaletteNumber(ClassicPrgRom rom, int team)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            Span<byte> ram = stackalloc byte[0x800];
            return ClassicCpuSpace.Read(ram, rom, 0xBDD6 + (Teams.EngineTeam(team) & 0x0F) * 2, 5);
        }

        /// <summary>The original's NES colour <paramref name="value"/> (1-3) of a team's sprite palette: 07:D12E reads palette number N
        /// from <c>$05AE</c>, then the 4 colours at the pointer <c>07:D1B7[2N]</c> (full brightness: unchanged). Value 2 is the shirt.</summary>
        public static byte PaletteColour(ClassicPrgRom rom, int team, int value)
        {
            if ((uint)value > 3) throw new ArgumentOutOfRangeException(nameof(value));
            Span<byte> ram = stackalloc byte[0x800];
            int number = PaletteNumber(rom, team);
            int pointer = ClassicCpuSpace.Read(ram, rom, 0xD1B7 + number * 2, 7) | ClassicCpuSpace.Read(ram, rom, 0xD1B8 + number * 2, 7) << 8;
            return (byte)(ClassicCpuSpace.Read(ram, rom, pointer + value, 7) & 0x3F);
        }

        /// <summary>Whether two sides' field kits clash (see the class).</summary>
        public static bool Clash(Kit field0, int team0, Kit field1, int team1, ClassicPrgRom rom, byte[] systemPalette)
        {
            if (field0 is null) throw new ArgumentNullException(nameof(field0));
            if (field1 is null) throw new ArgumentNullException(nameof(field1));
            if (field0[KitRole.Shirt].IsDefault && field1[KitRole.Shirt].IsDefault) return PaletteNumber(rom, team0) == PaletteNumber(rom, team1);
            (int r0, int g0, int b0) = Rgb(field0[KitRole.Shirt], rom, team0, systemPalette);
            (int r1, int g1, int b1) = Rgb(field1[KitRole.Shirt], rom, team1, systemPalette);
            return Abs(r0 - r1) < Threshold && Abs(g0 - g1) < Threshold && Abs(b0 - b1) < Threshold;
        }

        /// <summary>The match's kits after the clash rule. <paramref name="guestKits"/>: the guest team's kits in order (name, field,
        /// keeper), for example the pack set's kits of team 1 with the default first.</summary>
        public static MatchKits Resolve(MatchKits chosen, int team0, int team1, IReadOnlyList<(string Name, Kit Field, Kit Keeper)> guestKits,
            ClassicPrgRom rom, byte[] systemPalette)
        {
            if (chosen is null) throw new ArgumentNullException(nameof(chosen));
            if (guestKits is null) throw new ArgumentNullException(nameof(guestKits));
            bool Conflicts(Kit guest) => Clash(chosen.For(0, false), team0, guest, team1, rom, systemPalette)
                || Clash(chosen.For(0, true), team0, guest, team1, rom, systemPalette);
            if (!Conflicts(chosen.For(1, false)) && !Conflicts(chosen.For(1, true))) return chosen;
            foreach ((string name, Kit field, Kit keeper) in guestKits)
                if (name != chosen.Name(1) && !Conflicts(field) && !Conflicts(keeper))
                    return chosen.WithSide(1, field, keeper, name);
            Kit Separate(Kit guest)
            {
                if (!Conflicts(guest)) return guest;
                var dark = Darkened(guest, rom, team1, systemPalette);
                if (!Conflicts(dark)) return dark;
                // Darkening two already dark shirts can leave a clash. Three separated
                // greys guarantee a choice against the two home shirts at threshold 48.
                for (int grey = 0; grey <= 240; grey += 120)
                {
                    byte c = (byte)grey;
                    var alternate = dark.With(KitRole.Shirt, KitColour.Rgb(c, c, c)).With(KitRole.ShirtShade, default);
                    if (!Conflicts(alternate)) return alternate;
                }
                throw new InvalidOperationException("No distinct shirt colour.");
            }
            return chosen.WithSide(1, Separate(chosen.For(1, false)), Separate(chosen.For(1, true)), chosen.Name(1));
        }

        /// <summary>The kit at 5/8 brightness: shirt and shorts as RGB; an explicit shade too, a default shade follows (5/8 of an RGB
        /// light colour, E16.a).</summary>
        public static Kit Darkened(Kit kit, ClassicPrgRom rom, int team, byte[] systemPalette)
        {
            if (kit is null) throw new ArgumentNullException(nameof(kit));
            foreach (KitRole role in new[] { KitRole.Shirt, KitRole.Shorts, KitRole.ShirtShade, KitRole.ShortsShade })
            {
                bool shade = role == KitRole.ShirtShade || role == KitRole.ShortsShade;
                if (shade && kit[role].IsDefault) continue;
                (int r, int g, int b) = Rgb(kit[role], rom, team, systemPalette);
                kit = kit.With(role, KitColour.Rgb((byte)(r * 5 / 8), (byte)(g * 5 / 8), (byte)(b * 5 / 8)));
            }
            return kit;
        }

        private static int Abs(int v) => v < 0 ? -v : v;

        // A role's RGB; a default role is the team's shirt colour (colour 2: the original draws shirt and shorts in it, E16.a).
        private static (int R, int G, int B) Rgb(KitColour c, ClassicPrgRom rom, int team, byte[] systemPalette)
        {
            if (systemPalette is null || systemPalette.Length != 192) throw new ArgumentException("The system palette is 192 bytes.", nameof(systemPalette));
            if (c.IsRgb) return (c.R, c.G, c.B);
            int nes = (c.IsNes ? c.NesIndex : PaletteColour(rom, team, 2)) * 3;
            return (systemPalette[nes], systemPalette[nes + 1], systemPalette[nes + 2]);
        }
    }
}
