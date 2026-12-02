using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E16.d: the T358 players layer survives any animation state (developer, 2026-12-02: "Core stopped at step 397: pointer read
/// $2101" after the first goal of Korea against Senegal: the score sub-screen's movement indices are not the player table's).</summary>
public sealed class T358PlayersTests
{
    private static T358SpriteImage? Image()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        return File.Exists(path) ? T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path))) : null;
    }

    [SkippableFact]
    public void AnyMovementIndexAndDirectionIsDrawnWithoutReadingOutsideTheRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        T358SpriteImage? image = Image();
        Skip.If(image is null, "Private T358 ROM not available.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 13, team1: 12);
        byte[] ram = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();
        var players = new T358Players(image!, new byte[192]);
        var ppu = new PpuState(LocalAssets.Rom!.Chr);
        var parts = new List<SpritePart>();
        foreach (int screen in new[] { 0, 5 })
        {
            ram[0x58] = 0;
            ram[0x59] = (byte)screen;
            for (int index = 0; index < 256; index++)
                foreach (int direction in new[] { 0, 1, 3, 7, 0x80, 0xFF })
                {
                    for (int x = 0; x < T358Players.Objects; x++)
                    {
                        ram[0x459 + x] = (byte)index;
                        ram[0x46C + x] = (byte)direction;
                        ram[0x94 + x] = (byte)(index * 7);
                    }
                    players.Update(ram, rom, ppu);
                    parts.Clear();
                    players.Emit(ram, index % T358Players.Objects, 100, 100, 0xFF, 0, parts);
                }
        }

        Assert.True(T358Players.InPlay(Field(0, 2)));
        Assert.False(T358Players.InPlay(Field(0, 5)));
        Assert.False(T358Players.InPlay(Field(0, 8)));
        Assert.False(T358Players.InPlay(Field(2, 4)));
    }

    private static byte[] Field(int screen, int sub)
    {
        var ram = new byte[0x800];
        ram[0x58] = (byte)screen;
        ram[0x59] = (byte)sub;
        return ram;
    }
}
