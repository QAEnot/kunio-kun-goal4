using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests;

internal static class MenuTestAssets
{
    // Some tests need the ROM to prepare inputs before Compare creates the oracle.
    internal static NesRomImage RequireRom()
    {
        var rom = LocalAssets.Rom;
        Skip.If(rom is null, LocalAssets.MissingRomReason);
        return rom!;
    }

    internal static ClassicPrgRom Prg()
    {
        var rom = RequireRom();
        return new ClassicPrgRom(rom.Prg, rom.Chr);
    }
}
