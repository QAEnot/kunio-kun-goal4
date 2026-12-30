using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>CPU-side display lists and upload buffers. The PPU owns its own OAM and VRAM.
    /// These views follow writes by the game and by other display routines in the same frame.</summary>
    internal readonly ref struct ClassicVideoState
    {
        private readonly Span<byte> _ram;
        internal ClassicVideoState(Span<byte> ram) => _ram = ram;

        internal ref byte SplitCount => ref _ram[0x55];

        // 03:BF2F uses zero-page indexing. 03:BFA5 and 04:804B use absolute indexing.
        internal ref byte SpriteOrderWrapped(int index) => ref _ram[(ClassicLayout.Table.SpriteList + index) & 0xFF];
        internal Span<byte> OamPage => _ram.Slice(ClassicLayout.Table.OamY, 0x100);

        // 07:DE47/07:F0CE. The two tile columns use the stack page as data.
        internal Span<byte> FirstColumn => _ram.Slice(0x142, 26);
        internal Span<byte> SecondColumn => _ram.Slice(0x15C, 16);
        internal ref byte FirstColumnLow => ref _ram[0x58D];
        internal ref byte SecondColumnLow => ref _ram[0x58E];
        internal Span<byte> FirstAttributeAddresses => _ram.Slice(0x58F, 7);
        internal Span<byte> SecondAttributeAddresses => _ram.Slice(0x596, 4);
        internal Span<byte> FirstAttributes => _ram.Slice(0x59A, 7);
        internal Span<byte> SecondAttributes => _ram.Slice(0x5A1, 4);

        // 01:B0B9 reuses the 07:F382 address list for its column and block cursors.
        // B44C-B4AE reads four 2×2 blocks at offsets 0, 4, 8 and 12.
        internal byte FootprintMode => _ram[ClassicLayout.Table.FootprintHigh];
        internal ref byte FootprintIndex => ref _ram[ClassicLayout.Table.FootprintHigh + 1];
        internal ref byte FootprintAddressLow => ref _ram[ClassicLayout.Table.FootprintHigh + 2];
        internal ref byte FootprintAddressHigh => ref _ram[ClassicLayout.Table.FootprintHigh + 3];
        internal ref byte FootprintPicture => ref _ram[ClassicLayout.Table.FootprintLow + 1];
        internal Span<byte> FootprintTiles => new ClassicImage(_ram).FootprintTiles;

        // 07:EFE5 consumes the same buffers as the menu writer. A zero length
        // transfers 256 bytes and crosses the following queue headers.
        internal ClassicVramBuffer Attributes => new ClassicVramBuffer(_ram, 0);
        internal ClassicVramBuffer Graphics => new ClassicVramBuffer(_ram, 1);
        internal ClassicVramBuffer Palette => new ClassicVramBuffer(_ram, 2);
    }
}
