using System;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// The CPU side of the PPU and of the MMC3 registers that affect the picture, for the ported
    /// presentation code and for replaying recorded register writes. Loopy semantics (NESdev "PPU
    /// scrolling"): $2000 sets t bits 10-11; $2002 read clears w; $2005 first write sets fine x and
    /// t bits 0-4, second t bits 5-9 and 12-14; $2006 first write sets t bits 8-13 and clears bit 14,
    /// second sets t bits 0-7 and copies t to v three dots later
    /// (<see cref="PpuState.PendingV"/>; resolved by the renderer or by the next $2007 access); $2007 accesses v and adds 1 or 32 (PPUCTRL bit 2).
    /// Reads of $2007 below $3F00 are buffered. MMC3: $8000 bank select, $8001 CHR R0..R5 (PRG
    /// registers 6/7 are ignored here), $A000 mirroring; the IRQ registers are recorded only. The bus
    /// does not know where the beam is: writes while rendering are applied immediately, and the
    /// scanline at which they take effect is the caller's business (raster events, E4.2.d).
    /// </summary>
    /// <summary>The writer of a name-table byte, for <see cref="PpuBus.Source"/>.</summary>
    public enum NameTableSource
    {
        /// <summary>Anything else (VRAM queues, score board, setup text, screen loads).</summary>
        Other = 0,

        /// <summary>07:E3D9, the full upload of the field from its map.</summary>
        FullUpload,

        /// <summary>07:F0CE, the scroll columns and attributes built from the map by 07:DE47.</summary>
        Stream,

        /// <summary>07:F382, a footprint tile ($FF) from the queue $05E8/$05EC.</summary>
        Footprint,

        /// <summary>07:F166, the goal graphics at fixed name-table addresses; <see cref="PpuBus.SourceIndex"/> = the goal's
        /// 256 px page (0 = left goal, 3 = right goal).</summary>
        Goal,
    }

    public sealed class PpuBus
    {
        private readonly PpuState _state;
        private byte _readBuffer;

        public PpuBus(PpuState state) => _state = state ?? throw new ArgumentNullException(nameof(state));

        public PpuState State => _state;

        /// <summary>
        /// Called for every register write (address as written by the CPU, value) and for $4014
        /// (address $4014, value = page). Tests compare this sequence with the ROM's bus writes.
        /// </summary>
        public Action<int, byte>? Observer { get; set; }

        /// <summary>Which ported routine is writing the name tables now (set by the ports that matter to the field layer,
        /// E11.b); <see cref="NameTableSource.Other"/> otherwise.</summary>
        public NameTableSource Source { get; set; }

        /// <summary>With <see cref="NameTableSource.Footprint"/>: the footprint queue slot being written.</summary>
        public int SourceIndex { get; set; }

        /// <summary>Called for every $2007 write to the name tables ($2000-$2FFF, address normalised to $2000-$2FFF).</summary>
        public Action<int, byte>? NameTableWritten { get; set; }

        public byte OamAddress { get; private set; }

        public byte IrqLatch { get; private set; }
        public bool IrqReload { get; private set; }
        public bool IrqEnabled { get; private set; }

        /// <summary>Writes CPU address <paramref name="address"/> ($2000-$3FFF mirrors, $4014, $8000-$FFFF).</summary>
        public void Write(int address, byte value)
        {
            Observer?.Invoke(address, value);
            if (address >= 0x2000 && address < 0x4000) WriteRegister(address & 7, value);
            else if (address >= 0x8000 && address <= 0xFFFF) WriteMapper(address, value);
            else if (address != 0x4014) throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not a PPU or MMC3 register.");
            else throw new InvalidOperationException("$4014 needs the source page: use OamDma.");
        }

        /// <summary>$4014: copies the 256-byte CPU page into OAM starting at the OAM address.</summary>
        public void OamDma(ReadOnlySpan<byte> page) => OamDma(page, -1);

        /// <summary>$4014 with the page number for <see cref="Observer"/> (as ported code writes it).</summary>
        public void OamDma(ReadOnlySpan<byte> page, int pageNumber)
        {
            if (page.Length != 0x100) throw new ArgumentException("OAM DMA copies one 256-byte page.", nameof(page));
            if (pageNumber >= 0) Observer?.Invoke(0x4014, (byte)pageNumber);
            for (int i = 0; i < 0x100; i++) _state.Oam[(OamAddress + i) & 0xFF] = page[i];
        }

        /// <summary>Reads a PPU register; only $2002 (latch reset; the status value is not modelled), $2004 and $2007 are supported.</summary>
        public byte Read(int address)
        {
            switch (address & 7)
            {
                case 2:
                    _state.W = false;
                    return 0;
                case 4:
                    return _state.Oam[OamAddress];
                case 7:
                    _state.ResolvePendingV();
                    int a = _state.V & 0x3FFF;
                    byte value;
                    if (a >= 0x3F00)
                    {
                        value = _state.Palette[PpuState.PaletteIndex(a)];
                        _readBuffer = _state.Vram[_state.VramIndex(a & 0x2FFF)];
                    }
                    else
                    {
                        value = _readBuffer;
                        _readBuffer = Fetch(a);
                    }

                    Increment();
                    return value;
                default:
                    throw new NotSupportedException($"Reading PPU register ${0x2000 + (address & 7):X4} is not modelled.");
            }
        }

        private void WriteRegister(int register, byte value)
        {
            PpuState s = _state;
            switch (register)
            {
                case 0:
                    s.Control = value;
                    s.T = (s.T & ~0x0C00) | ((value & 3) << 10);
                    break;
                case 1:
                    s.Mask = value;
                    break;
                case 2:
                    break;                                                  // read-only
                case 3:
                    OamAddress = value;
                    break;
                case 4:
                    s.Oam[OamAddress] = value;
                    OamAddress++;
                    break;
                case 5:
                    if (!s.W)
                    {
                        s.FineX = value & 7;
                        s.T = (s.T & ~0x001F) | (value >> 3);
                    }
                    else s.T = (s.T & ~0x73E0) | ((value & 7) << 12) | ((value >> 3) << 5);
                    s.W = !s.W;
                    break;
                case 6:
                    if (!s.W) s.T = (s.T & 0x00FF) | ((value & 0x3F) << 8);
                    else
                    {
                        s.T = (s.T & 0x7F00) | value;
                        s.PendingV = s.T;
                        s.PendingVDots = PpuState.AddressCopyDelay;
                    }
                    s.W = !s.W;
                    break;
                case 7:
                    s.ResolvePendingV();
                    int target = s.V & 0x3FFF;
                    if (target >= 0x2000 && target < 0x3F00) NameTableWritten?.Invoke(0x2000 | (target & 0x0FFF), value);
                    Store(target, value);
                    Increment();
                    break;
            }
        }

        private void WriteMapper(int address, byte value)
        {
            switch (address & 0xE001)
            {
                case 0x8000: _state.BankSelect = value; break;
                case 0x8001:
                    int register = _state.BankSelect & 7;
                    if (register < 6) _state.ChrBanks[register] = value;
                    break;
                case 0xA000: _state.Mirroring = (value & 1) != 0 ? PpuMirroring.Horizontal : PpuMirroring.Vertical; break;
                case 0xA001: break;                                         // PRG-RAM protect
                case 0xC000: IrqLatch = value; break;
                case 0xC001: IrqReload = true; break;
                case 0xE000: IrqEnabled = false; break;
                case 0xE001: IrqEnabled = true; break;
            }
        }

        private void Increment() => _state.V = (_state.V + ((_state.Control & 0x04) != 0 ? 32 : 1)) & 0x7FFF;

        private byte Fetch(int a) => a < 0x2000 ? _state.ReadChr(a) : _state.Vram[_state.VramIndex(a)];

        private void Store(int a, byte value)
        {
            if (a >= 0x3F00) _state.Palette[PpuState.PaletteIndex(a)] = value;
            else if (a >= 0x2000) _state.Vram[_state.VramIndex(a)] = value;
            // Pattern memory is CHR ROM: writes are ignored.
        }
    }
}
