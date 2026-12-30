using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>E27.c: one opaque pixel of a drawn object: offset from the object's point (Y up from the ground is negative) and the NES
    /// colour index.</summary>
    public readonly struct ObjectPixel
    {
        public ObjectPixel(int x, int y, byte colour) { X = x; Y = y; Colour = colour; }
        public int X { get; }
        public int Y { get; }
        public byte Colour { get; }
    }

    /// <summary>
    /// E27.c: the ball (object 12) as the match draws it, for previews outside a match (the team editor's supers tab): the metasprite of
    /// 04:8031 (<see cref="SpriteLayer.Emit(Span{byte}, ClassicPrgRom, ReadOnlySpan{byte}, bool, List{SpritePart})"/>) for an animation
    /// byte and sprite set, tiles from the sprite pattern table $1000 (MMC3 R2-R5: $05B8 = 8 as at kickoff, the ball's bank $05BB in R5),
    /// colours from the sprite palettes the match builds (07:D0D5) with the dry ball's palette (07:D5EF: 07:D617[2]) at full brightness.
    /// </summary>
    public sealed class BallSprite
    {
        private const int Ball = 12, Lifted = 0x80;
        private static readonly byte[] BallList = { Ball };

        private readonly ClassicPrgRom _rom;
        private readonly PpuState _ppu;
        private readonly byte[] _colours = new byte[0x20];
        private readonly byte[] _ram = new byte[ClassicMatch.StateSize];
        private readonly List<SpritePart> _parts = new List<SpritePart>();

        /// <param name="rom">The PRG (metasprite tables, palettes).</param>
        /// <param name="chr">The CHR of the content (the PPU's pattern memory).</param>
        public BallSprite(ClassicPrgRom rom, ReadOnlyMemory<byte> chr)
        {
            _rom = rom ?? throw new ArgumentNullException(nameof(rom));
            _ppu = new PpuState(chr);
            _ppu.ChrBanks[2] = 8;                                                     // $05B8 (05:BD38 at kickoff)
            var ram = new byte[ClassicMatch.StateSize];
            new ClassicImage(ram).Brightness = 0x40;                                                        // full brightness
            ClassicSpritePalette.SelectForBall(ram, Ball, rom);                       // $050D = 0: the dry ball's palette
            ClassicSpritePalette.BuildBuffer(ram, rom);
            new ClassicMatchState(ram).PaletteBuffer.CopyTo(_colours);
        }

        /// <summary>The 32 NES colour indices of the palettes (16-31 the sprites').</summary>
        public ReadOnlySpan<byte> Colours => _colours;

        /// <summary>Clears <paramref name="into"/> and adds the pixels of the ball with animation byte <paramref name="animation"/> (bit 7
        /// clear = mirrored), sprite set <paramref name="set"/> and CHR bank <paramref name="bank"/>, later parts over earlier ones as the
        /// PPU shows them; offsets from the ball's point on the ground.</summary>
        public void Pixels(byte animation, byte set, byte bank, List<ObjectPixel> into)
        {
            if (into is null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            Span<byte> ram = _ram;
            ram.Clear();
            var image = new ClassicImage(ram);
            image.FixedHudLine = 0xFF;                                                         // no HUD line
            image.Ball.LiftedY = Lifted; image.Ball.ScreenY = Lifted;
            image.Ball.Animation = animation;
            image.Ball.SpriteSet = set;
            _parts.Clear();
            SpriteLayer.Emit(ram, _rom, BallList, false, _parts);
            _ppu.ChrBanks[5] = bank;
            var at = new Dictionary<(int, int), int>();
            foreach (SpritePart p in _parts)                                          // emission order: the last OAM slot (lowest priority) first
            {
                bool flipX = (p.Attributes & 0x40) != 0, flipY = (p.Attributes & 0x80) != 0;
                int row = p.Attributes & 3;
                for (int r = 0; r < 8; r++)
                {
                    int address = 0x1000 | p.Tile << 4 | (flipY ? 7 - r : r);
                    byte lo = _ppu.ReadChr(address), hi = _ppu.ReadChr(address + 8);
                    for (int c = 0; c < 8; c++)
                    {
                        int bit = flipX ? c : 7 - c;
                        int v = (lo >> bit & 1) | (hi >> bit & 1) << 1;
                        if (v == 0) continue;
                        var key = (p.X + c, p.Y + 1 + r - Lifted);
                        var pixel = new ObjectPixel(key.Item1, key.Item2, _colours[0x10 + row * 4 + v]);
                        if (at.TryGetValue(key, out int i)) into[i] = pixel;
                        else { at[key] = into.Count; into.Add(pixel); }
                    }
                }
            }
        }
    }
}
