using System;

namespace Kunio.Game.Presentation.Ppu
{
    /// <summary>Name-table mirroring selected by MMC3 <c>$A000</c> bit 0.</summary>
    public enum PpuMirroring
    {
        /// <summary>$A000 bit 0 = 0: $2000/$2800 share one table, $2400/$2C00 the other.</summary>
        Vertical = 0,

        /// <summary>$A000 bit 0 = 1: $2000/$2400 share one table, $2800/$2C00 the other.</summary>
        Horizontal = 1,
    }

    /// <summary>
    /// The PPU state the renderer reads: 2 KiB name-table RAM with mirroring, palette RAM, OAM,
    /// PPUCTRL/PPUMASK, the internal scroll registers (loopy v, t, fine x, w) and the pattern memory
    /// as the MMC3 maps it (R0/R1 2 KiB, R2..R5 1 KiB, bank-select bit 7 swaps the halves).
    /// Register semantics (writes through $2000-$2007) belong to <c>PpuBus</c>; this class holds state
    /// and the scanline-level scroll progression of a rendering PPU.
    /// </summary>
    public sealed class PpuState
    {
        public const int VramSize = 0x800;
        public const int ChrBankSize = 0x400;

        private readonly ReadOnlyMemory<byte> _chr;
        private readonly int _chrBankMask;

        /// <param name="chr">CHR ROM, a power-of-two number of 1 KiB banks (the game: 128 KiB).</param>
        public PpuState(ReadOnlyMemory<byte> chr)
        {
            int banks = chr.Length / ChrBankSize;
            if (chr.Length == 0 || chr.Length % ChrBankSize != 0 || (banks & (banks - 1)) != 0)
                throw new ArgumentException("CHR must be a power-of-two number of 1 KiB banks.", nameof(chr));
            _chr = chr;
            _chrBankMask = banks - 1;
        }

        public byte[] Vram { get; } = new byte[VramSize];

        /// <summary>32 bytes of palette RAM ($3F00-$3F1F); use <see cref="PaletteIndex"/> for mirrors.</summary>
        public byte[] Palette { get; } = new byte[0x20];

        public byte[] Oam { get; } = new byte[0x100];

        public PpuMirroring Mirroring { get; set; }

        /// <summary>PPUCTRL ($2000).</summary>
        public byte Control { get; set; }

        /// <summary>PPUMASK ($2001).</summary>
        public byte Mask { get; set; }

        /// <summary>Current VRAM address (loopy v, 15 bits: fine Y, name table, coarse Y, coarse X).</summary>
        public int V { get; set; }

        /// <summary>Temporary VRAM address (loopy t).</summary>
        public int T { get; set; }

        /// <summary>Fine X scroll (0..7).</summary>
        public int FineX { get; set; }

        /// <summary>First/second write toggle of $2005/$2006.</summary>
        public bool W { get; set; }

        /// <summary>
        /// The second $2006 write copies t to v about three dots later (NESdev; Mesen agrees, E4.2.d).
        /// While <see cref="PendingVDots"/> is non-zero, <see cref="PendingV"/> is the value v will take.
        /// </summary>
        public int PendingV { get; set; }

        /// <summary>Dots until the pending t→v copy; 0 when none is pending.</summary>
        public int PendingVDots { get; set; }

        /// <summary>The delay of the t→v copy after the second $2006 write.</summary>
        public const int AddressCopyDelay = 3;

        /// <summary>Completes a pending t→v copy now (any access that uses v, or the start of a frame).</summary>
        public void ResolvePendingV()
        {
            if (PendingVDots == 0) return;
            V = PendingV;
            PendingVDots = 0;
        }

        /// <summary>Advances the pending t→v copy by one dot.</summary>
        public void TickPendingV()
        {
            if (PendingVDots != 0 && --PendingVDots == 0) V = PendingV;
        }

        /// <summary>The hardware limit of eight sprites per scanline (on, the default, like the NES and Mesen); off draws
        /// every sprite in range (client video option, E4.7.b: no flicker from the limit).</summary>
        public bool SpriteLimit { get; set; } = true;

        /// <summary>Off hides every sprite (tests of the background alone, E11.b). On by default.</summary>
        public bool ShowSprites { get; set; } = true;

        /// <summary>MMC3 bank select ($8000); only bit 7 (CHR A12 inversion) affects the PPU.</summary>
        public byte BankSelect { get; set; }

        /// <summary>MMC3 CHR registers R0..R5 (1 KiB bank numbers; R0/R1 ignore bit 0).</summary>
        public byte[] ChrBanks { get; } = new byte[6];

        public bool BackgroundEnabled => (Mask & 0x08) != 0;
        public bool SpritesEnabled => (Mask & 0x10) != 0;
        public bool RenderingEnabled => (Mask & 0x18) != 0;

        /// <summary>Pattern-memory byte at PPU address $0000-$1FFF through the MMC3 CHR mapping.</summary>
        public byte ReadChr(int address) => _chr.Span[ChrOffset(address)];

        internal ReadOnlySpan<byte> ChrBank(int address) =>
            _chr.Span.Slice(ChrOffset(address & ~(ChrBankSize - 1)), ChrBankSize);

        /// <summary>E16.b: the CHR ROM offset PPU address $0000-$1FFF maps to (MMC3 CHR mapping).</summary>
        public int ChrOffset(int address)
        {
            int slot = (address >> 10) & 7;
            if ((BankSelect & 0x80) != 0) slot ^= 4;
            int bank = slot switch
            {
                0 => ChrBanks[0] & 0xFE,
                1 => ChrBanks[0] | 1,
                2 => ChrBanks[1] & 0xFE,
                3 => ChrBanks[1] | 1,
                _ => ChrBanks[slot - 2],
            };
            return ((bank & _chrBankMask) << 10) | (address & 0x3FF);
        }

        /// <summary>Offset in <see cref="Vram"/> of name-table address $2000-$3EFF under the current mirroring.</summary>
        public int VramIndex(int address)
        {
            int table = (address >> 10) & 3;
            int physical = Mirroring == PpuMirroring.Vertical ? table & 1 : table >> 1;
            return (physical << 10) | (address & 0x3FF);
        }

        /// <summary>Offset in <see cref="Palette"/> of $3F00-$3FFF: 32-byte mirror, $3F10/14/18/1C alias $3F00/04/08/0C.</summary>
        public static int PaletteIndex(int address)
        {
            int i = address & 0x1F;
            return (i & 0x13) == 0x10 ? i & 0x0F : i;
        }

        /// <summary>Palette entry as the renderer outputs it (6 bits; PPUMASK greyscale applied).</summary>
        public byte PaletteColor(int index)
        {
            int color = Palette[PaletteIndex(index)] & 0x3F;
            return (byte)((Mask & 0x01) != 0 ? color & 0x30 : color);
        }

        /// <summary>
        /// Pre-render line: with rendering on, the PPU copies the horizontal bits (dot 257) and then the
        /// vertical bits (dots 280-304) of t into v, so the first visible line starts from t.
        /// </summary>
        public void BeginFrame()
        {
            if (RenderingEnabled) V = T & 0x7FFF;
        }

        /// <summary>
        /// End of a visible line with rendering on: increment the vertical position of v (dot 256),
        /// then copy the horizontal bits of t (dot 257).
        /// </summary>
        public void EndLine()
        {
            if (!RenderingEnabled) return;
            IncrementY();
            CopyHorizontal();
        }

        // A dot hook can change t or rendering between these two operations.
        internal void CopyHorizontal() => V = (V & ~0x041F) | (T & 0x041F);

        internal void IncrementY()
        {
            int v = V;
            if ((v & 0x7000) != 0x7000) v += 0x1000;
            else
            {
                v &= ~0x7000;
                int y = (v >> 5) & 0x1F;
                if (y == 29) { y = 0; v ^= 0x0800; }
                else if (y == 31) y = 0;
                else y++;
                v = (v & ~0x03E0) | (y << 5);
            }
            V = v;
        }
    }
}
