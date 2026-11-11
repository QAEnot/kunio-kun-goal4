using Kunio.Nes.Oracle;

namespace Kunio.Nes.Oracle.Tests;

public class Mmc3Tests
{
    /// <summary>16 banks of 8 KiB; every byte holds its bank number.</summary>
    private static NesBus CreateBus()
    {
        byte[] prg = new byte[16 * 0x2000];
        for (int i = 0; i < prg.Length; i++) prg[i] = (byte)(i / 0x2000);
        return new NesBus(prg);
    }

    [Fact]
    public void UnknownRegistersLeaveOnlyFixedLastBankReadable()
    {
        NesBus bus = CreateBus();
        Assert.Equal(15, bus.Read(0xE000));
        Assert.False(bus.UnknownRead);

        bus.Read(0x8000);
        Assert.True(bus.UnknownRead);
    }

    [Fact]
    public void Mode0MapsR6At8000AndSecondLastAtC000()
    {
        NesBus bus = CreateBus();
        bus.Write(0x8000, 0x06); bus.Write(0x8001, 3);
        bus.Write(0x8000, 0x07); bus.Write(0x8001, 5);
        Assert.Equal(3, bus.Read(0x8000));
        Assert.Equal(5, bus.Read(0xA000));
        Assert.Equal(14, bus.Read(0xC000));
        Assert.Equal(15, bus.Read(0xE000));
        Assert.False(bus.UnknownRead);
    }

    [Fact]
    public void Mode1SwapsR6AndSecondLast()
    {
        NesBus bus = CreateBus();
        bus.Write(0x8000, 0x46); bus.Write(0x8001, 3);
        bus.Write(0x8000, 0x47); bus.Write(0x8001, 5);
        Assert.Equal(14, bus.Read(0x8000));
        Assert.Equal(5, bus.Read(0xA000));
        Assert.Equal(3, bus.Read(0xC000));
    }

    [Fact]
    public void RegisterAliasesDecodeWithE001Mask()
    {
        NesBus bus = CreateBus();
        bus.Write(0x9FFE, 0x06); // alias of $8000
        bus.Write(0x9FFF, 9);    // alias of $8001
        Assert.Equal(9, bus.Read(0x8000));
    }

    [Fact]
    public void JournalRollbackRestoresRamAndMapper()
    {
        NesBus bus = CreateBus();
        bus.PokeRam(0x10, 1);
        bus.Mapper.SetState(0x00, 3, 5);
        bus.BeginJournal();
        bus.Write(0x0010, 2);
        bus.Write(0x8000, 0x06);
        bus.Write(0x8001, 7);
        bus.Rollback();
        Assert.Equal(1, bus.PeekRam(0x10));
        Assert.Equal(3, bus.Read(0x8000));
    }
}
