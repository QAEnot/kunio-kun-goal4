using System;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class Hud
    {
        // A wider camera for the whistle. Compose at sprite resolution before scaling.
        private void StudioScene(Span<byte> canvas, int width, int left, int top, int size, bool compact, byte[] portrait)
        {
            const int w = 36, h = 22;
            int scale = compact ? 1 : 2;
            int x = compact ? left + (size - w) / 2 : left + size - 3 - w * scale;
            int y = top + HeightFor(width) - (compact ? 5 : 3) - h * scale;
            Span<byte> picture = stackalloc byte[w * h];
            picture.Fill(Studio);
            var stage = new StudioPixels(picture, w, h);
            int t = _commentary.Age;
            switch (_commentary.Studio)
            {
                case Commentary.Scene.Tea: stage.Tea(portrait, t); break;
                case Commentary.Scene.Bottle: stage.Throw(portrait, t); break;
                case Commentary.Scene.Jump: stage.Jump(portrait, t); break;
            }
            for (int row = 0; row < h * scale; row++)
                for (int col = 0; col < w * scale; col++)
                    canvas[(y + row) * width + x + col] = picture[row / scale * w + col / scale];

            int centre = compact ? left + size / 2 : (left + x) / 2;
            string call = _translate?.Invoke(_commentary.Caption) ?? "LIVE";
            CaptionLines(canvas, width, centre, top + (compact ? 14 : 25), call, 8);
        }

        private readonly ref struct StudioPixels
        {
            private readonly Span<byte> _pixels;
            private readonly int _width, _height;

            public StudioPixels(Span<byte> pixels, int width, int height)
            {
                _pixels = pixels;
                _width = width;
                _height = height;
            }

            private void Put(int x, int y, byte ink)
            {
                if ((uint)x < _width && (uint)y < _height) _pixels[y * _width + x] = ink;
            }

            // Rows separated by slashes. Rotate around the centre of the bottle's 9x9 cell.
            private void Paint(int x, int y, string pattern, int turns = 0)
            {
                int u = 0, v = 0;
                foreach (char c in pattern)
                {
                    if (c == '/') { v++; u = 0; continue; }
                    int dx = u++, dy = v;
                    if (c == ' ') continue;
                    for (int i = 0; i < turns; i++) (dx, dy) = (8 - dy, dx);
                    Put(x + dx, y + dy, c switch
                    {
                        '#' => Backdrop, 'w' => Text, 'b' => 0x3C, 'r' => 0x26, 'p' => 0x15,
                        's' => 0x37, 'o' => 0x27, 'd' => 0x17, 'g' => MeterOn, _ => Accent
                    });
                }
            }

            private void Head(byte[] portrait, int x, int y)
            {
                for (int r = 0; r < 13; r++)
                    for (int c = 0; c < PortraitWidth; c++)
                    {
                        byte ink = portrait[r * PortraitWidth + c];
                        if (ink != Studio) Put(x + c, y + r, ink);
                    }
            }

            private const string Shirt = "  ########## / #bb#oooo#wb#/#bwwp####pwwb#/#bb#pppppp#bb#/ ##ppp#pppp##/  #ppp*pppp#/  #ppp#pppp#/  ##########";
            private const string Fist = " ### /#sso#/#soo#/ #o# ";
            private const string Spark = "  *  /  w  /*www*/  w  /  *  ";

            private void Desk()
            {
                for (int x = 0; x < _width; x++)
                {
                    Put(x, 20, 0x27);
                    Put(x, 21, 0x17);
                }
            }

            public void Tea(byte[] portrait, int t)
            {
                int lift = Clamp(t - 4, 0, 5) - Clamp(t - 24, 0, 5);
                bool hot = t >= 25 && t < 38;
                int y = hot ? 0 : 1;
                Paint(11, y + 12, Shirt);
                Head(portrait, hot ? 12 : 10, y);
                Desk();
                int cx = 8 + lift / 2, cy = 14 - lift;
                Paint(cx + 2, cy + 3, " #ooooooo#/#osssooo#/ #######");
                Paint(cx, cy, " ######## /#wddddww###/#wwwwwbw# w#/#wwwwwbw###/ #bbbbw# /  #####  ");
                Paint(cx + 7, cy + 3, Fist);
                Paint(21, 17, Fist);
                if (hot)
                {
                    Paint(4, 2, "w   w/ w w /  w  / w w /w   w");
                    Paint(29, 1, "rr/rr/rr/rr/  /ww");
                }
                for (int i = 0; i < 2; i++)
                {
                    int rise = (t / 2 + i * 3) % 6;
                    Paint(cx + i * 3 - rise / 2, cy - 3 - rise, (rise & 1) == 0 ? " b/b " : "b / b");
                }
            }

            public void Jump(byte[] portrait, int t)
            {
                // Squash, two hops, then land. The chair stays put behind the presenter.
                ReadOnlySpan<byte> hop = stackalloc byte[] { 4, 5, 5, 3, 1, 0, 0, 0, 1, 3, 4, 5 };
                int y = t < 48 ? hop[t / 2 % hop.Length] : 4;
                Paint(8, 15, "  ################## / #rrrrrrrrrrrrrrrrrr#/#rpppppppppppppppppp#/#rpppppppppppppppppp#/#rpppppppppppppppppp#");
                Paint(11, y + 12, Shirt);
                Head(portrait, 10, y);
                int hand = 5 + y * 2;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i <= 6; i++)
                    {
                        int ay = hand + 2 + (y + 12 - hand) * i / 6;
                        Paint(16 + side * (10 - i * 2 / 3), ay, "#so#/#oo#");
                    }
                    Paint(16 + side * 10, hand, Fist);
                }
                Desk();
                if (t < 6) return;
                for (int i = 0; i < 12; i++)
                {
                    int cx = (i * 13 + (t / 4 + i) % 3) % _width;
                    int cy = (t / 2 + i * 7) % 24 - 3;
                    if (cx >= 11 && cx <= 22 && cy > y + 5 && cy < y + 13) continue;
                    byte ink = (i % 3) switch { 0 => Accent, 1 => 0x26, _ => MeterOn };
                    Put(cx, cy, ink);
                    Put(cx + (t / 3 + i) % 2, cy + 1, ink);
                }
                if (y < 3) Paint(t < 24 ? 0 : 30, 8, Spark);
            }

            public void Throw(byte[] portrait, int t)
            {
                int recoil = t >= 32 && t < 37 ? 2 : 0;
                int x = 16 + recoil;
                Paint(x + 1, 13, Shirt);
                Head(portrait, x, 1);
                Desk();
                Paint(x + 10, 17, Fist);
                int hand = t < 8 ? 15 : t < 21 ? 9 : 16;
                Paint(hand + 2, 15, "  ########/#sssssssoo#/#oooooooo#/ ########");
                Paint(hand, 14, Fist);
                // Wind up, let go, bounce off the edge of the booth and hit the headset.
                const string bottle = "   rr/   ##/   wg/  #wg#/  #wg#/  #ww#/  #rr#/  #gg#/  ####";
                if (t < 32)
                {
                    int bx = t < 8 ? 13 : t < 20 ? 13 - (t - 8) * 15 / 12 : -2 + (t - 20) * 18 / 12;
                    int arc = t < 8 ? 0 : t < 20 ? t - 8 : t - 20;
                    int by = t < 8 ? 10 - t / 2 : (t < 20 ? 7 : 6) - arc * (12 - arc) / 6;
                    Paint(bx, by, bottle, t < 8 ? 0 : (t / 2) & 3);
                    if (t >= 18 && t < 23) Paint(0, 6, Spark);
                    if (t < 12) Paint(28, 1, "r r/rr rr/  r /rr rr/ r r");
                }
                else
                {
                    Paint(17 - Clamp(t - 32, 0, 9), 6 + Clamp(t - 32, 0, 10), bottle, t < 42 ? (t / 2) & 3 : 1);
                    if (t < 37) Paint(17, 5, Spark);
                    Paint(12 + (t / 3 % 4), 1, Spark);
                    Paint(30, 2 + (t / 3 % 3), Spark);
                }
            }
        }
    }
}
