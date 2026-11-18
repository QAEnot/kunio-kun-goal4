using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class PpuBusTests
{
    private static PpuBus Bus() => new(new PpuState(new byte[0x20000]));

    [Fact]
    public void LoopyScrollSequenceFromTheNesdevWiki()
    {
        // NESdev "PPU scrolling", register-by-register example.
        PpuBus bus = Bus();
        PpuState s = bus.State;
        bus.Write(0x2000, 0x00);
        Assert.Equal(0, s.T & 0x0C00);
        bus.Read(0x2002);
        Assert.False(s.W);
        bus.Write(0x2005, 0x7D);                    // 01111 101
        Assert.Equal(0x000F, s.T);
        Assert.Equal(5, s.FineX);
        Assert.True(s.W);
        bus.Write(0x2005, 0x5E);                    // 01011 110
        Assert.Equal(0x616F, s.T);
        Assert.False(s.W);
        bus.Write(0x2006, 0x3D);
        Assert.Equal(0x3D6F, s.T);
        bus.Write(0x2006, 0xF0);
        Assert.Equal(0x3DF0, s.T);
        Assert.Equal(PpuState.AddressCopyDelay, s.PendingVDots);  // v follows three dots later
        s.ResolvePendingV();
        Assert.Equal(0x3DF0, s.V);
    }

    [Fact]
    public void ControlSetsTheNameTableBitsOfT()
    {
        PpuBus bus = Bus();
        bus.Write(0x2000, 0x03);
        Assert.Equal(0x0C00, bus.State.T);
        Assert.Equal(0x03, bus.State.Control);
        bus.Write(0x2008, 0x01);                    // register mirror
        Assert.Equal(0x0400, bus.State.T);
    }

    [Fact]
    public void DataWritesIncrementBy1Or32AndHitPaletteMirrors()
    {
        PpuBus bus = Bus();
        PpuState s = bus.State;
        bus.Write(0x2006, 0x20); bus.Write(0x2006, 0x1F);
        bus.Write(0x2007, 0xAA); bus.Write(0x2007, 0xBB);
        Assert.Equal(0xAA, s.Vram[0x1F]);
        Assert.Equal(0xBB, s.Vram[0x20]);
        bus.Write(0x2000, 0x04);
        bus.Write(0x2006, 0x24); bus.Write(0x2006, 0x00);
        bus.Write(0x2007, 1); bus.Write(0x2007, 2);
        Assert.Equal(1, s.Vram[0x400]);
        Assert.Equal(2, s.Vram[0x420]);
        Assert.Equal(0x2440, s.V);                  // $2007 resolved the pending copy first
        bus.Write(0x2000, 0x00);
        bus.Write(0x2006, 0x3F); bus.Write(0x2006, 0x10);
        bus.Write(0x2007, 0x30);
        Assert.Equal(0x30, s.Palette[0]);
        bus.Write(0x2006, 0x3F); bus.Write(0x2006, 0x25);
        bus.Write(0x2007, 0x16);
        Assert.Equal(0x16, s.Palette[5]);
    }

    [Fact]
    public void BufferedReadsBelowThePaletteDirectAbove()
    {
        PpuBus bus = Bus();
        PpuState s = bus.State;
        s.Vram[0x100] = 0x11; s.Vram[0x101] = 0x22; s.Palette[3] = 0x2A;
        bus.Write(0x2006, 0x21); bus.Write(0x2006, 0x00);
        Assert.Equal(0, bus.Read(0x2007));          // stale buffer
        Assert.Equal(0x11, bus.Read(0x2007));
        Assert.Equal(0x22, bus.Read(0x2007));
        bus.Write(0x2006, 0x3F); bus.Write(0x2006, 0x03);
        Assert.Equal(0x2A, bus.Read(0x2007));
    }

    [Fact]
    public void Mmc3ChrRegistersMirroringIrqAndOam()
    {
        PpuBus bus = Bus();
        PpuState s = bus.State;
        for (int r = 0; r < 8; r++) { bus.Write(0x8000, (byte)(0x80 | r)); bus.Write(0x8001, (byte)(0x10 + r)); }
        Assert.Equal(new byte[] { 0x10, 0x11, 0x12, 0x13, 0x14, 0x15 }, s.ChrBanks);
        Assert.Equal(0x87, s.BankSelect);
        bus.Write(0xA000, 1);
        Assert.Equal(PpuMirroring.Horizontal, s.Mirroring);
        bus.Write(0xBFFE, 0);                       // $A000 mirror (even address)
        Assert.Equal(PpuMirroring.Vertical, s.Mirroring);
        bus.Write(0xC000, 0xB8); bus.Write(0xC001, 0); bus.Write(0xE001, 0);
        Assert.Equal(0xB8, bus.IrqLatch);
        Assert.True(bus.IrqReload);
        Assert.True(bus.IrqEnabled);
        bus.Write(0xE000, 0);
        Assert.False(bus.IrqEnabled);

        bus.Write(0x2003, 0x10);
        var page = new byte[256];
        for (int i = 0; i < 256; i++) page[i] = (byte)i;
        bus.OamDma(page);
        Assert.Equal(0, s.Oam[0x10]);
        Assert.Equal(0xF0, s.Oam[0]);
    }
}
