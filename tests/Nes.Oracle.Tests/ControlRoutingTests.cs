using Kunio.Nes.Oracle;

namespace Kunio.Nes.Oracle.Tests;

public class ControlRoutingTests
{
    [SkippableFact]
    public void PositionControlSignBitBlocksDirectPadInputGate()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        // 04:B4C9..B4DE: no hardware reads/cross-bank calls before the tested branch.
        // Stop before the next JSR; this proves routing, not the later action semantics.
        for (byte pad = 0; pad < 4; pad++)
        foreach (byte slot in new byte[] { 0, 1, 10, 11 })
        for (int flags = 0; flags < 256; flags++)
        {
            var bus = new NesBus(LocalAssets.Rom!);
            bus.LoadRam(new byte[0x800]);
            bus.Mapper.SetState(0, 8, 9);
            bus.PokeRam(0x568 + pad, slot);
            bus.PokeRam(0x650 + slot, (byte)flags);
            bus.PokeRam(0x479 + slot, 0x80); // action gate allows direct input when sign flag is clear
            var cpu = new Cpu6502(bus) { PC = 0xB4C9, X = pad };
            for (int i = 0; i < 12 && cpu.PC != 0xB4DE && cpu.PC != 0xB724; i++) cpu.Step();
            Assert.False(bus.UnknownRead);
            Assert.Equal((flags & 0x80) == 0 ? 0xB4DE : 0xB724, cpu.PC);
        }
    }
}
