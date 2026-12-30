using System;
using System.Collections.Generic;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>Local artwork in field and stadium name-table coordinates. Zero keeps the live pixel.
    /// Other entries are NES index + 1. Never changes the tile, its priority bit or the gameplay map.</summary>
    public sealed partial class StadiumSkin
    {
        public const int StandWidth = 512, StandHeight = 240;
        public const int PitchSize = FieldLayer.Width * FieldLayer.Height, StandSize = StandWidth * StandHeight;
        public const int Pitch = 0, Shade = 1, Line = 2, Goal = 3, Fans = 4, Banner = 5, Roles = 6;
        private readonly byte[] _field, _stands, _colours;
        public const int AtlasWidth = 512, AtlasHeight = 128;
        private readonly byte[]? _tiles;
        private readonly int _pattern;

        // The base pitch is copied at construction. Boards, crowds and overlays can change its pixels.
        internal int FieldVersion { get; private set; }

        public StadiumSkin(byte[] field, byte[] stands, byte[] colours, int pattern, byte[]? tiles = null)
        {
            if (tiles != null) _tiles = Copy(tiles, AtlasWidth * AtlasHeight);
            _field = Copy(field, PitchSize);
            _stands = Copy(stands, StandSize);
            _colours = Copy(colours, Roles);
            if ((uint)pattern > 3) throw new ArgumentOutOfRangeException(nameof(pattern));
            _pattern = pattern;
        }

        private static byte[] Copy(byte[] data, int length)
        {
            if (data == null || data.Length != length || Array.Exists(data, c => c > 64))
                throw new ArgumentException("Invalid stadium layer.");
            return (byte[])data.Clone();
        }

        // A visible pixel belongs to at most one board, even with many overlapping objects.
        // Store only those pixels. Rendering a frame never allocates or calls the editor.
        private sealed class Board
        {
            public byte[] Layer = null!;
            public int[] Destination = null!, Seconds = null!;
            public byte[][] Pages = null!;
            public int Cycle, Current = -1;
        }
        private readonly List<Board> _boards = new List<Board>();
        private long _shownFrames;

        public void AddBoard(bool stands, int x, int y, int width, int height, byte[] owners, byte owner,
            int[] seconds, Func<int, byte[]> render)
        {
            byte[] layer = stands ? _stands : _field;
            int stride = stands ? StandWidth : FieldLayer.Width;
            if (width <= 0 || height <= 0 || x < 0 || y < 0 || x > stride - width ||
                y > layer.Length / stride - height || owners.Length != layer.Length || seconds.Length < 2)
                throw new ArgumentException("Invalid advertising board");
            var source = new List<int>();
            var destination = new List<int>();
            for (int j = 0; j < height; j++)
            for (int i = 0; i < width; i++)
            {
                int offset = (y + j) * stride + x + i;
                if (owners[offset] != owner) continue;
                source.Add(j * width + i);
                destination.Add(offset);
            }
            if (source.Count == 0) return;
            var board = new Board { Layer = layer, Destination = destination.ToArray(),
                Seconds = (int[])seconds.Clone(), Pages = new byte[seconds.Length][] };
            for (int i = 0; i < seconds.Length; i++)
            {
                if (seconds[i] <= 0) throw new ArgumentOutOfRangeException(nameof(seconds));
                board.Cycle = checked(board.Cycle + seconds[i]);
                var pixels = render(i);
                if (pixels.Length != width * height) throw new ArgumentException("Invalid board pixels");
                var page = board.Pages[i] = new byte[source.Count];
                for (int k = 0; k < page.Length; k++)
                {
                    byte value = pixels[source[k]];
                    if (value == 0 || value > 64) throw new ArgumentException("Invalid board ink");
                    page[k] = value;
                }
            }
            _boards.Add(board);
        }

        public void ShowBoards(long seconds)
        {
            if (seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            foreach (var board in _boards)
            {
                int time = (int)(seconds % board.Cycle), page = 0;
                while (time >= board.Seconds[page]) time -= board.Seconds[page++];
                if (page == board.Current) continue;
                board.Current = page;
                if (board.Layer == _field) FieldVersion++;
                byte[] data = board.Pages[page];
                for (int i = 0; i < data.Length; i++) board.Layer[board.Destination[i]] = data[i];
            }
        }

        // MatchRate.FramesPerStep keeps presentation at 60 frames/second at each simulation rate.
        internal void TickBoards()
        {
            if (_boards.Count == 0 && _overlays.Count == 0) return;
            ShowDecorations(_shownFrames, _goalFrame, _eventSide, _event, _crowdClock - 1);
            if (_shownFrames % 60 == 0) ShowBoards(_shownFrames / 60);
            _shownFrames++;
        }

        private static byte Tint(byte ink, byte original, byte white) =>
            ink == 0 ? original : StadiumArt.Dim((byte)(ink - 1), white);

        // Pattern is a user-selected decoration. Only transform the field's ground colours.
        // Leave puddles and changed tiles (footprints and moving net) to the live layer.
        public byte FieldPixel(int x, int y, int slot, byte original, byte white, byte light, byte shade)
        {
            int index = y * FieldLayer.Width + x;
            byte ink = _pitchOverlay?[index] ?? 0;
            if (ink == 0) ink = _field[index];
            if (ink != 0) return Tint(ink, original, white);
            if (slot == 1 || slot == 5 || slot == 13) return Tint(_colours[Line], original, white);
            if (slot == 2 || slot == 14) return Tint(_colours[Goal], original, white);
            if (slot != 0 && slot != 3 && slot != 7) return original;
            bool dark = _pattern switch
            {
                1 => (x & 32) != 0,
                2 => ((x ^ y) & 32) != 0,
                3 => ((x + y) & 32) != 0,
                _ => slot != 0
            };
            return Tint(_colours[dark ? Shade : Pitch], _pattern == 0 ? original : dark ? shade : light, white);
        }

        // The scoreboard and its supports on the second name table stay legible in every design.
        public static bool Scoreboard(int x, int y) => x >= 288 && x < 480 && y >= 32 && y < 144;

        public byte StandPixel(int x, int y, byte original, byte white, int tilePixel = -1)
        {
            x &= 511;
            if (y < 0) y = ((y % 128) + 128) % 128;
            if (y >= StandHeight) y = 232 + (y & 7);
            if (Scoreboard(x, y)) return original;
            int index = y * StandWidth + x;
            byte ink = _standOverlay?[index] ?? 0;
            if (ink == 0) ink = _stands[index];
            if (ink == 0 && _tiles != null && tilePixel >= 0) ink = _tiles[tilePixel];
            if (ink == 0)
            {
                // Colours measured on the T358 half-time background, including the original fade.
                if (y < 144 && original == StadiumArt.Dim(0x2B, white)) ink = _colours[Fans];
                if (y >= 144 && y < 192 && original == StadiumArt.Dim(0x12, white)) ink = _colours[Banner];
                if (y >= 192 && original == StadiumArt.Dim(0x2A, white)) ink = _colours[Pitch];
                if (y >= 192 && original == StadiumArt.Dim(0x1A, white)) ink = _colours[Shade];
            }
            return Tint(ink, original, white);
        }
    }
}
