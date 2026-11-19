using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class ClassicBanksTests
{
    [SkippableFact]
    public void BankHelpersMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xEED3);
        int calls = 0;
        for (int i = 0; i < 300; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            int bank = random.Next(7);
            (ushort entry, Action<byte[], PpuBus> port) = (i % 3) switch
            {
                0 => ((ushort)0xEED3, (r, b) => ClassicBanks.SwitchPrg(r, b, bank)),
                1 => ((ushort)0xEE7D, (r, b) => ClassicBanks.BackgroundChr(r, b)),
                _ => ((ushort)0xEE9A, (Action<byte[], PpuBus>)((r, b) => ClassicBanks.SpriteChr(r, b))),
            };
            byte[] rom = (byte[])ram.Clone(), core = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, rom, new CpuRegisters((byte)bank, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            var log = new List<string>();
            port(core, PortTestKit.RecordingBus(log));
            string context = $"#{i} ${entry:X4} bank {bank}";
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, context);
            PortTestKit.AssertRam(rom, core, context);
            calls++;
        }
        Assert.Equal(300, calls);
    }
}
