using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen0DTests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen0DTests(ITestOutputHelper output) => this.output = output;

    // ACFC/ACFF: the window rows wait for the NMI's VRAM flush (full NMI, not modelled by the oracle call).
    [SkippableFact]
    public void MenuScreen0DMatchesRom() => MenuScreenRomCheck.Run(output, 0x0D, 11, 0xA778, (random, ram) =>
    {
        ram[0x5D1] = (byte)random.Next(0x0C);                                   // selected player
        // cursor: $40 + step only in the timed sequence (state 4), otherwise an item/player 0..11 or $FF
        ram[0x5CA] = (byte)(random.Next(4) == 0 ? 0xFF : ram[0x5C9] == 4 && random.Next(2) == 0 ? 0x40 | random.Next(6) : random.Next(0x0C));
        ram[0x5D0] = (byte)random.Next(4);
        ram[0x5E1] = (byte)random.Next(5);
        ram[0x606] = (byte)random.Next(0x31);
        ram[0x60A] = (byte)(random.Next(2) == 0 ? 0xFF : 0);
        ram[0x609] = (byte)random.Next(0x40);
        ram[0x60B] = (byte)random.Next(0x20);
        if (random.Next(3) == 0) ram[0x605] = (byte)(0x80 | (ram[0x605] & 0x0C));
        if (random.Next(4) != 0) ram[0x08] &= 0x0F;
    }, 3000, "ACFC", "ACFF");
}
