using System;

namespace Kunio.Game.Core
{
    /// <summary>Live menu workspace shared by the title, half-time and results routines.
    /// The same bytes have different roles during a match. See 05:80DF and 02:AE49.</summary>
    internal readonly ref struct ClassicMenuState
    {
        private readonly Span<byte> _image;
        internal ClassicMenuState(Span<byte> image) => _image = image;

        // 05:817E and 05:822A. On the team screen the second cursor uses the slot byte.
        internal ref byte State => ref _image[ClassicLayout.Match.OptionCounter];
        internal ref byte Cursor => ref CursorAt(0);
        internal ref byte CursorAt(int offset) => ref _image[ClassicLayout.Match.Option + offset];
        internal ref byte Slot => ref CursorAt(1);
        internal ref byte Team => ref _image[ClassicLayout.Match.ShootoutCounter];
        internal ref byte Code => ref _image[ClassicLayout.Match.OptionButton];
        internal ref byte CursorShift => ref _image[ClassicLayout.Match.OptionOffset];
        internal ref byte Call => ref _image[0x5D0];
        internal ref byte Player => ref _image[ClassicLayout.Match.OptionPlayer];
        internal ref byte Delay => ref _image[0x5D2];
        internal ref byte FirstItem => ref _image[0x5E1];
        internal ref byte CrowdUpdate => ref _image[ClassicLayout.Table.FootprintHigh];

        // 05:B913 and B3DE. A raw password cursor can reach adjacent fields.
        internal ref byte Password(int offset) => ref _image[0x46E + offset];
        internal ref byte MatchesPlayed => ref _image[0x556];

        // Title and end sequence timers. The title script reuses animation-frame bytes.
        internal ref byte PreservedOnReset => ref _image[0x588];
        internal ref byte TimerLow => ref _image[0x589];
        internal ref byte TimerHigh => ref _image[0x58A];
        internal ref byte ResultsPage => ref _image[0x58C];
        internal ref byte ScriptStep => ref _image[0x95];
        internal ref byte TargetHeight => ref _image[0x96];
        internal ref byte ScriptCounter => ref _image[0x97];
        internal ref byte Script => ref _image[0x9E];

        internal ClassicMenuText Text => new ClassicMenuText(_image);
        internal ClassicVramBuffer First => new ClassicVramBuffer(_image, 0);
        internal ClassicVramBuffer Second => new ClassicVramBuffer(_image, 1);
        internal ClassicVramBuffer Third => new ClassicVramBuffer(_image, 2);

        // Power-on paths FD8F..FE0B and ED39. The seed lookup at $70,Y can cross the page.
        internal Span<byte> Stack => _image.Slice(0x100, 0x100);
        internal Span<byte> Oam => _image.Slice(0x200, 0x100);
        internal ref byte SeedSource(int offset) => ref _image[0x70 + offset];
        internal ref byte Seed(int index) => ref _image[ClassicLayout.Match.RandomLow + index];
        internal void FillPage(int page, byte value) => _image.Slice((page & 7) << 8, 0x100).Fill(value);

        // AE50..AE62 deliberately leave $600 and $68F untouched.
        internal void ClearTitleWorkspace()
        {
            _image.Slice(0x601, 0x8E).Clear();
            _image.Slice(0x300, 0x300).Clear();
        }
    }

    /// <summary>00:AE86. Address and position have opposite byte orders.</summary>
    internal readonly ref struct ClassicMenuText
    {
        private readonly Span<byte> _image;
        internal ClassicMenuText(Span<byte> image) => _image = image;
        internal ref byte Start => ref _image[0x604];
        internal ref byte Mode => ref _image[0x605];
        internal ref byte Number => ref _image[0x606];
        internal ref byte AddressHigh => ref _image[0x607];
        internal ref byte AddressLow => ref _image[0x608];
        internal ref byte PositionLow => ref _image[0x609];
        internal ref byte PositionHigh => ref _image[0x60A];
        internal ref byte AlternatePosition => ref _image[0x60B];
        internal ref byte Delay => ref _image[0x60C];
        internal ref byte Wait => ref _image[0x60D];
        internal ref byte Speed => ref _image[0x60E];
        internal ref byte LineLow => ref _image[0x60F];
        internal ref byte LineHigh => ref _image[0x610];

        // B233/B24C. The item copy starts at index 1 and shares byte 0 with the name terminator.
        internal Span<byte> PlayerName => _image.Slice(0x611, 6);
        internal Span<byte> ItemName => _image.Slice(0x616, 9);
    }

    /// <summary>07:EFAD. Three 35-byte uploads with separate increment flags.
    /// Indexed writes can cross the nominal payload boundary in the original code.</summary>
    internal readonly ref struct ClassicVramBuffer
    {
        private readonly Span<byte> _image;
        private readonly int _index;
        internal ClassicVramBuffer(Span<byte> image, int index)
        {
            _image = image;
            _index = index;
        }

        private const int Stride = ClassicLayout.Match.TileAddressHigh - ClassicLayout.Match.AttributeAddressHigh;
        internal int BaseAddress => ClassicLayout.Match.AttributeAddressHigh + Stride * _index;
        internal ref byte Increment => ref _image[ClassicLayout.Match.AttributeControl + _index];
        internal ref byte AddressHigh => ref ByteAt(0);
        internal ref byte AddressLow => ref ByteAt(1);
        internal ref byte Length => ref ByteAt(2);
        internal ref byte Tile(int index) => ref ByteAt(3 + index);
        internal ref byte ByteAt(int offset) => ref _image[BaseAddress + offset];
    }
}
