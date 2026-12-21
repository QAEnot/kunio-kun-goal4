using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Sprites;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests;

public sealed class T358MisakoTests
{
    [SkippableFact]
    public void SettingsPosesCoverTheWholeFigureAndOnlyTheMouthMoves()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        var image = T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path)));
        Assert.True(image.HasMisako);
        var idle = image.MisakoPose(false);
        var speaking = image.MisakoPose(true);
        Assert.Equal(26 * 37, idle.Length);
        Assert.Equal(idle.Length, speaking.Length);
        Assert.Contains(idle.Take(26), ink => ink != 0);
        Assert.Contains(idle.TakeLast(26), ink => ink != 0);
        Assert.Equal(new[] { 10 * 26 + 12, 10 * 26 + 13 },
            Enumerable.Range(0, idle.Length).Where(i => idle[i] != speaking[i]));
    }
}
