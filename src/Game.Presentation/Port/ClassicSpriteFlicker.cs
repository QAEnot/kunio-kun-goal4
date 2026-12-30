using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicSpriteFlicker
    {
        /// <summary>03:BF23: on even frames reverse crowded sprite lists or reorder a nearby object group.</summary>
        public static void Run(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            var game = new ClassicImage(ram);
            var video = new ClassicVideoState(ram);
            var scratch = game.Scratch;
            if ((game.Frame & 1) != 0) return; // BF23-BF29
            int x = (game.SpriteCount - 1) & 0xFF, y = 0; // BF2A-BF2D
            do
            {
                if (video.SpriteOrderWrapped(x) < 12) y = (y + 1) & 0xFF; // BF2F-BF35: zero-page indexed read
                x = (x - 1) & 0xFF; // BF36
            } while (x < 0x80); // BF37
            if (y >= 8) // BF39-BF3B
            {
                x = (game.SpriteCount - 1) & 0xFF; y = 0; // BF3D-BF40
                do
                {
                    scratch[0x1C + y] = video.SpriteOrderWrapped(x); // BF42-BF44
                    y = (y + 1) & 0xFF; // BF47
                    x = (x - 1) & 0xFF; // BF48
                } while (x < 0x80); // BF49
                x = (game.SpriteCount - 1) & 0xFF; y = (y - 1) & 0xFF; // BF4B-BF4E
                do
                {
                    video.SpriteOrderWrapped(x) = scratch[0x1C + y]; // BF4F-BF52
                    y = (y - 1) & 0xFF; // BF54
                    x = (x - 1) & 0xFF; // BF55
                } while (x < 0x80); // BF56
                return;
            }
            int difference = game.Ball.YLow - game.Ball.ZLow; // BF59-BF5D
            scratch[0x1F] = (byte)difference; // BF60
            scratch[0x20] = (byte)(game.Ball.YHigh - game.Ball.ZHigh - (difference < 0 ? 1 : 0)); // BF62-BF68
            x = 12; y = 0; // BF6A-BF6C
            do
            {
                if ((game.Slot(x).Visibility & 1) != 0) // BF6E-BF72
                {
                    difference = game.Slot(x).YLow - scratch[0x1F]; // BF74-BF78
                    scratch[0x1C] = (byte)difference; // BF7A
                    int high = (game.Slot(x).YHigh - scratch[0x20] - (difference < 0 ? 1 : 0)) & 0xFF; // BF7C-BF7F
                    if (high == 0 && scratch[0x1C] < 0x18) // BF81-BF87
                    {
                        scratch[0x2C + y] = (byte)x; // BF89-BF8A
                        y++; // BF8D
                        if (y == 6) break; // BF8E-BF90
                    }
                }
                x--; // BF92
            } while (x >= 0); // BF93
            if (y < 4) return; // BF95-BF97
            scratch[0x1C] = (byte)y; // BF99
            scratch[0x1D] = 0; // BF9B-BF9D
            x = (game.SpriteCount - 1) & 0xFF; // BF9F-BFA1
            do
            {
                y = scratch[0x1C] - 1; // BFA2-BFA4
                int a = game.SpriteList(x); // BFA5: absolute indexed, unlike BF2F
                do
                {
                    if (a == scratch[0x2C + y]) // BFA8-BFAB
                    {
                        // BFB1/BFB5 buffers $32..$37 and $38..$3D hold six matches.
                        // Duplicate/corrupt lists can overrun them and overwrite their own indexes.
                        if (scratch[0x1D] >= 6)
                            throw new NotSupportedException("03:BFB1: more than six sprite matches overlap the temporary buffers.");
                        scratch[0x44] = (byte)y; // BFAD
                        y = scratch[0x1D]; // BFAF
                        scratch[0x32 + y] = (byte)a; // BFB1
                        scratch[0x38 + y] = (byte)x; // BFB4-BFB5
                        scratch[0x1D]++; // BFB8
                        y = scratch[0x44]; // BFBA
                        a = game.SpriteList(x); // BFBC
                    }
                    y--; // BFBF
                } while (y >= 0); // BFC0
                x = (x - 1) & 0xFF; // BFC2
            } while (x < 0x80); // BFC3
            scratch[0x1C] = 0; // BFC5-BFC7
            x = (scratch[0x1D] - 1) & 0xFF; // BFC9-BFCB
            do
            {
                y = scratch[0x1C]; // BFCC
                int a = scratch[0x32 + y]; // BFCE
                y = scratch[(0x38 + x) & 0xFF]; // BFD1: zero-page indexed read
                game.SpriteList(y) = (byte)a; // BFD3
                scratch[0x1C]++; // BFD6
                x = (x - 1) & 0xFF; // BFD8
            } while (x < 0x80); // BFD9
        }
    }
}
