using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>The colour roles of a kit (E16.a). The names in packs are <c>KitFile.Roles</c> (camel case, same order).</summary>
    public enum KitRole
    {
        Outline,
        Skin,
        Hair,
        Shirt,
        ShirtShade,
        Shorts,
        ShortsShade,
        Socks,
    }

    /// <summary>One colour of a kit: the original's (<see cref="Default"/>), an NES colour index, or RGB.</summary>
    public readonly struct KitColour : IEquatable<KitColour>
    {
        private const byte DefaultKind = 0, NesKind = 1, RgbKind = 2;
        private readonly byte _kind;

        private KitColour(byte kind, byte index, byte r, byte g, byte b)
        {
            _kind = kind; NesIndex = index; R = r; G = g; B = b;
        }

        /// <summary>The colour the original draws for the role (it follows the live sprite palette, fades included).</summary>
        public static KitColour Default => default;

        /// <summary>An NES colour $00-$3F, shown through the system palette.</summary>
        public static KitColour Nes(byte index) =>
            index < 0x40 ? new KitColour(NesKind, index, 0, 0, 0) : throw new ArgumentOutOfRangeException(nameof(index));

        public static KitColour Rgb(byte r, byte g, byte b) => new KitColour(RgbKind, 0, r, g, b);

        public bool IsDefault => _kind == DefaultKind;
        public bool IsNes => _kind == NesKind;
        public bool IsRgb => _kind == RgbKind;
        public byte NesIndex { get; }
        public byte R { get; }
        public byte G { get; }
        public byte B { get; }

        public bool Equals(KitColour other) => _kind == other._kind && NesIndex == other.NesIndex && R == other.R && G == other.G && B == other.B;
        public override bool Equals(object? obj) => obj is KitColour c && Equals(c);
        public override int GetHashCode() => _kind | NesIndex << 8 | R << 16 | G << 24 ^ B;
        public override string ToString() => IsDefault ? "default" : IsNes ? $"nes:{NesIndex:X2}" : $"#{R:X2}{G:X2}{B:X2}";
    }

    /// <summary>A team's kit (E16.a): up to 8 colours by <see cref="KitRole"/>. Immutable; <see cref="Original"/> has every role default.</summary>
    public sealed class Kit
    {
        public const int Roles = 8;
        private readonly KitColour[] _colours;

        private Kit(KitColour[] colours) => _colours = colours;

        /// <summary>The original's colours for every role.</summary>
        public static Kit Original { get; } = new Kit(new KitColour[Roles]);

        public KitColour this[KitRole role] => _colours[Index(role)];

        /// <summary>Every role default.</summary>
        public bool IsOriginal => Array.TrueForAll(_colours, c => c.IsDefault);

        /// <summary>This kit with <paramref name="role"/> set to <paramref name="colour"/>.</summary>
        public Kit With(KitRole role, KitColour colour)
        {
            var copy = (KitColour[])_colours.Clone();
            copy[Index(role)] = colour;
            return new Kit(copy);
        }

        private static int Index(KitRole role) => (uint)role < Roles ? (int)role : throw new ArgumentOutOfRangeException(nameof(role));
    }

    /// <summary>
    /// The per-object RGB colours of the modern view's sprites (E16.a), from the teams' kits.
    /// <para>
    /// Colour indices <see cref="FirstColour"/>-255 of the modern canvas are RGB colours of this table (indices below are NES colours):
    /// 12 rows of 16, row o for player object o. A T358 player part (<see cref="T358Players"/>) uses slot 1-15 of a row; slots 3-6 (shirt
    /// light and dark, shorts light and dark, research/notes/T358-SPRITES.md) come from the kit here, the others from
    /// <see cref="T358Players"/>. Slot 0 is transparent for those parts, so the 12 slot-0 indices carry the kit colours of the original's
    /// 2-bit player sprites: group g (side + 2 × keeper) and pixel value v 1-3 at row 3g + v − 1.
    /// </para>
    /// <para>
    /// The original draws a player with its side's sprite palette (04:83BC: 1 for even objects, 2 for odd; keepers too): value 1 the
    /// outline, 2 the kit (shirt and shorts in one colour), 3 the skin. So a 2-bit part maps 1 → <see cref="KitRole.Outline"/>,
    /// 2 → <see cref="KitRole.Shirt"/>, 3 → <see cref="KitRole.Skin"/>. A default role keeps the PPU's colour index, so default kits give
    /// the frames of before, index for index.
    /// </para>
    /// </summary>
    public sealed class SpritePalettes
    {
        /// <summary>The first colour index of the table, the rows and colours per row.</summary>
        public const int FirstColour = 0x40, Objects = 12, RowColours = 16;

        /// <summary>Bytes of <see cref="Colours"/>: RGB of the indices <see cref="FirstColour"/>-255.</summary>
        public const int Bytes = (256 - FirstColour) * 3;

        private const byte PpuColour = 0xFF;
        private readonly byte[] _system;
        private readonly byte[] _rgb = new byte[Bytes];
        private readonly byte[] _chr = new byte[12];
        private readonly Dictionary<(int Team, bool Keeper), Kit> _kits = new Dictionary<(int, bool), Kit>();

        /// <param name="systemPalette">The 64 NES colours (192 bytes RGB).</param>
        public SpritePalettes(byte[] systemPalette)
        {
            if (systemPalette is null || systemPalette.Length != 192) throw new ArgumentException("The system palette is 192 bytes.", nameof(systemPalette));
            _system = (byte[])systemPalette.Clone();
            Array.Fill(_chr, PpuColour);
        }

        /// <summary>RGB of the colour indices <see cref="FirstColour"/>-255 (3 bytes each), valid after <see cref="Update"/>.</summary>
        public ReadOnlySpan<byte> Colours => _rgb;

        /// <summary>The 16 colours (48 bytes) of row <paramref name="o"/>.</summary>
        internal Span<byte> Row(int o) => _rgb.AsSpan(o * RowColours * 3, RowColours * 3);

        /// <summary>Sets the kit of team <paramref name="team"/> (the new modes' numbering, <see cref="Teams"/>), field players or keeper.</summary>
        public void SetKit(int team, bool keeper, Kit kit)
        {
            if (team < 0 || team >= MatchConfig.TeamCount) throw new ArgumentOutOfRangeException(nameof(team));
            _kits[(team, keeper)] = kit ?? throw new ArgumentNullException(nameof(kit));
        }

        /// <summary>The kit of a team (<see cref="Kit.Original"/> when none was set).</summary>
        public Kit KitOf(int team, bool keeper) => _kits.TryGetValue((team, keeper), out Kit? kit) ? kit : Kit.Original;

        /// <summary>E20.c: the match's kits by side. When set, player object o wears side (o &amp; 1)'s kit (keeper: o ≥ 10) and the
        /// per-team kits (<see cref="SetKit"/>) are not used; null: the per-team kits.</summary>
        public MatchKits? Match { get; set; }

        // The kit of player object o in this frame.
        private Kit KitOfObject(ReadOnlySpan<byte> ram, int o) => Match is { } match ? match.For(o & 1, o >= 10) : KitOf(TeamOf(ram, o), o >= 10);

        /// <summary>The colour index of the slot-0 entry of group <paramref name="group"/>, value <paramref name="value"/> (1-3).</summary>
        public static int ChrIndex(int group, int value) => FirstColour + (group * 3 + value - 1) * RowColours;

        /// <summary>Colour group of a player object: side + 2 × keeper.</summary>
        public static int Group(int o) => (o & 1) + (o >= 10 ? 2 : 0);

        /// <summary>Resolves the kits of this frame's players; once per frame before rendering (every frame: the field view can be drawn
        /// in a frame whose step began outside play; the team map takes any RAM).</summary>
        public void Update(Span<byte> ram, ClassicPrgRom rom, PpuState ppu) => Update(ram, rom, ppu, null);

        /// <summary>As above. With <paramref name="sheets"/> (only while T358's players are not drawn) the rows hold the sheets' colours
        /// instead of T358's kit slots: slot 1-8 = <see cref="KitRole"/> 0-7, slots 9-15 the sheets' own colours.</summary>
        public void Update(Span<byte> ram, ClassicPrgRom rom, PpuState ppu, SpriteSheets? sheets)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            for (int o = 0; o < Objects; o++)
            {
                int palette = ClassicCpuSpace.Read(ram, rom, 0x83BC + o, 4) & 3;
                byte kitNes = ppu.PaletteColor(0x10 + palette * 4 + 2);
                Kit kit = KitOfObject(ram, o);
                Span<byte> row = Row(o);
                if (sheets == null)
                {
                    Shade(kit[KitRole.Shirt], kit[KitRole.ShirtShade], kitNes, row.Slice(9), row.Slice(12));
                    Shade(kit[KitRole.Shorts], kit[KitRole.ShortsShade], kitNes, row.Slice(15), row.Slice(18));
                    continue;
                }
                // Defaults for art with more colours (this project's choice): outline and hair colour 1 of the side's palette, skin
                // colour 3, shirt and shorts colour 2 with their shades as above, socks the shirt's colour.
                byte outline = ppu.PaletteColor(0x10 + palette * 4 + 1), skin = ppu.PaletteColor(0x10 + palette * 4 + 3);
                Single(kit[KitRole.Outline], outline, Slot(row, KitRole.Outline));
                Single(kit[KitRole.Skin], skin, Slot(row, KitRole.Skin));
                Single(kit[KitRole.Hair], outline, Slot(row, KitRole.Hair));
                Shade(kit[KitRole.Shirt], kit[KitRole.ShirtShade], kitNes, Slot(row, KitRole.Shirt), Slot(row, KitRole.ShirtShade));
                Shade(kit[KitRole.Shorts], kit[KitRole.ShortsShade], kitNes, Slot(row, KitRole.Shorts), Slot(row, KitRole.ShortsShade));
                if (kit[KitRole.Socks].IsDefault) Slot(row, KitRole.Shirt).CopyTo(Slot(row, KitRole.Socks));
                else Put(kit[KitRole.Socks], Slot(row, KitRole.Socks));
                sheets.OwnColours.CopyTo(row.Slice((Kit.Roles + 1) * 3));
            }

            for (int g = 0; g < 4; g++)
            {
                int o = (g & 1) + (g >= 2 ? 10 : 0);
                Kit kit = KitOfObject(ram, o);
                for (int v = 1; v <= 3; v++)
                {
                    KitColour c = kit[v == 1 ? KitRole.Outline : v == 2 ? KitRole.Shirt : KitRole.Skin];
                    int i = g * 3 + v - 1;
                    if (c.IsDefault) _chr[i] = PpuColour;
                    else if (c.IsNes) _chr[i] = c.NesIndex;
                    else
                    {
                        int index = ChrIndex(g, v);
                        Put(c, _rgb.AsSpan((index - FirstColour) * 3, 3));
                        _chr[i] = (byte)index;
                    }
                }
            }
        }

        /// <summary>The colour index of pixel <paramref name="value"/> (1-3) of a 2-bit sprite part of <paramref name="owner"/> (a player
        /// object 0-11, or -1) with OAM <paramref name="attributes"/>: the kit's colour, or the PPU's for a default role.</summary>
        public byte ChrColour(PpuState ppu, int owner, int attributes, int value)
        {
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            if ((uint)owner < Objects)
            {
                byte c = _chr[Group(owner) * 3 + value - 1];
                if (c < FirstColour) return (byte)((ppu.Mask & 0x01) != 0 ? c & 0x30 : c);   // greyscale as PaletteColor
                if (c != PpuColour) return c;
            }
            return ppu.PaletteColor(0x10 | ((attributes & 3) << 2) | value);
        }

        /// <summary>The team (new modes' numbering) of player object <paramref name="o"/>.</summary>
        public static int TeamOf(ReadOnlySpan<byte> ram, int o)
        {
            var image = new ClassicImageReader(ram);
            return Teams.FromEngine(image.Team(o & 1).Identity, image.Roster(o) % 12).Team;
        }

        /// <summary>The colour index of sheet index <paramref name="value"/> (1-15) of player <paramref name="owner"/> (row slot = index).</summary>
        public static int SheetColour(int owner, int value) => FirstColour + owner * RowColours + value;

        private static Span<byte> Slot(Span<byte> row, KitRole role) => row.Slice(((int)role + 1) * 3, 3);

        private void Single(KitColour colour, byte nes, Span<byte> rgb)
        {
            if (colour.IsDefault) Nes(nes, rgb);
            else Put(colour, rgb);
        }

        // A light colour and its dark shade. Default light: the original's kit colour; default shade: the NES colour a row darker (E16.c)
        // of an NES light colour, or 5/8 of an RGB light colour (this project's choice, not the ROM's).
        private void Shade(KitColour light, KitColour dark, byte kitNes, Span<byte> lightRgb, Span<byte> darkRgb)
        {
            if (light.IsRgb) Put(light, lightRgb);
            else Nes(light.IsNes ? light.NesIndex : kitNes, lightRgb);
            if (!dark.IsDefault) Put(dark, darkRgb);
            else if (light.IsRgb)
            {
                darkRgb[0] = (byte)(light.R * 5 / 8); darkRgb[1] = (byte)(light.G * 5 / 8); darkRgb[2] = (byte)(light.B * 5 / 8);
            }
            else Nes(Darker(light.IsNes ? light.NesIndex : kitNes), darkRgb);
        }

        private void Put(KitColour c, Span<byte> rgb)
        {
            if (c.IsNes) { Nes(c.NesIndex, rgb); return; }
            rgb[0] = c.R; rgb[1] = c.G; rgb[2] = c.B;
        }

        private void Nes(byte colour, Span<byte> rgb)
        {
            int c = (colour & 0x3F) * 3;
            rgb[0] = _system[c]; rgb[1] = _system[c + 1]; rgb[2] = _system[c + 2];
        }

        /// <summary>The NES colour a row darker (E16.c: the kit's dark shade).</summary>
        public static byte Darker(byte colour)
        {
            int c = colour & 0x3F;
            if (c == 0x20 || c == 0x30) return 0x10;
            return (byte)(c >= 0x10 && (c & 0x0F) < 0x0D ? c - 0x10 : c);
        }
    }
}
