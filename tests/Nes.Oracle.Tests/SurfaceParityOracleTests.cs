namespace Kunio.Nes.Oracle.Tests;

public sealed class SurfaceParityOracleTests
{
    // Match frame two polls generic work first. Even a screen change does not prevent
    // that upload. The count is consumed only on a later stable visit with empty heads.
    [SkippableTheory]
    [InlineData(0x693)]
    [InlineData(0x6B6)]
    [InlineData(0x6D9)]
    public void PendingUploadThenTransitionThenStableField(int pending)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var oracle = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, InitialPpuControl = 0 };
        var ram = new byte[2048];
        ram[0x59] = ram[0x5A] = 2;
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[pending] = pending == 0x6D9 ? (byte)0x3F : (byte)0x20;
        ram[pending + 2] = 1;
        ram[0x5F0] = 2;
        ram[0x5E8] = ram[0x5E9] = 0x20;
        ram[0x5EC] = 0x61;
        ram[0x5ED] = 0xBA;
        var slots = ram[0x5E8..0x5F0];

        void Upload(int count)
        {
            var result = oracle.Call(0xF340, ram, new CpuRegisters(), 0, 6, 7);
            Assert.False(result.UnknownRead);
            Assert.Equal(count, ram[0x5F0]);
            Assert.Equal(slots, ram[0x5E8..0x5F0]);
            Assert.Equal(0xFF, ram[pending]);
        }

        Upload(2);
        ram[0x5A] = 1;
        Upload(2);
        ram[0x5A] = 2;
        Upload(0);
    }
}
