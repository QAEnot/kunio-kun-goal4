using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E20.h: kit picks from T358's kit table (16 shirts, 16 shorts), the default pick, the computer's non-clashing pick.</summary>
public sealed class KitPickTests
{
    private static T358SpriteImage? Image()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        return File.Exists(path) ? T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path))) : null;
    }

    [Fact]
    public void BytesNibblesAndSavedForm()
    {
        Assert.Equal(0x3A, KitPick.Of(0xA, 3));
        Assert.Equal(0x0F, KitPick.Of(-1, 16));                              // both wrap
        Assert.Equal(0xA, KitPick.Shirt(0x3A));
        Assert.Equal(3, KitPick.Shorts(0x3A));
        var pick = new KitPick(0x3A, 0x05);
        Assert.Equal("3A05", pick.ToString());
        Assert.True(KitPick.TryParse("3A05", out KitPick back));
        Assert.Equal(pick, back);
        Assert.False(KitPick.TryParse("3A0", out _));
        Assert.False(KitPick.TryParse("ZZ00", out _));
        Assert.False(KitPick.TryParse(null, out _));
        Assert.Equal(new KitPick(0x3A, 0x11), pick.With(true, 0x11));
        Assert.Equal(new KitPick(0x11, 0x05), pick.With(false, 0x11));
    }

    [SkippableFact]
    public void KitsAreTheTablesColoursAndTheComputerNeverClashes()
    {
        T358SpriteImage? image = Image();
        Skip.If(image is null, "Private T358 ROM not available.");
        Span<byte> rgb = stackalloc byte[12];
        for (int kit = 0; kit < 256; kit++)
        {
            image!.KitColours(kit, rgb);
            Kit k = KitPick.ToKit(image, (byte)kit);
            Assert.Equal(KitColour.Rgb(rgb[0], rgb[1], rgb[2]), k[KitRole.Shirt]);
            Assert.Equal(KitColour.Rgb(rgb[3], rgb[4], rgb[5]), k[KitRole.ShirtShade]);
            Assert.Equal(KitColour.Rgb(rgb[6], rgb[7], rgb[8]), k[KitRole.Shorts]);
            Assert.Equal(KitColour.Rgb(rgb[9], rgb[10], rgb[11]), k[KitRole.ShortsShade]);
            Assert.True(k[KitRole.Skin].IsDefault);
            Assert.True(KitPick.Clashes(image, (byte)kit, (byte)kit));
        }

        var shirts = new HashSet<(byte, byte, byte)>();
        for (int i = 0; i < KitPick.Colours; i++) shirts.Add(KitPick.Colour(image!, 0, i));
        Assert.Equal(16, shirts.Count);                                     // 16 different shirts

        for (int opponent = 0; opponent < 256; opponent++)
            for (uint seed = 1; seed < 40; seed++)
            {
                KitPick pick = KitPick.RandomAgainst(image!, (byte)opponent, seed * 2654435761u);
                Assert.False(KitPick.Clashes(image!, pick.Field, (byte)opponent));
                var both = new KitPick((byte)opponent, (byte)(opponent >> 4));
                var cpu = KitPick.RandomAgainst(image!, both, seed);
                foreach (byte own in new[] { cpu.Field, cpu.Keeper })
                    foreach (byte other in new[] { both.Field, both.Keeper })
                        Assert.False(KitPick.Clashes(image!, own, other));
            }
        Assert.Equal(KitPick.RandomAgainst(image!, 0x3A, 77), KitPick.RandomAgainst(image!, 0x3A, 77));
    }

    [SkippableFact]
    public void DefaultPicksAreTheHacksBootKitsAndDoNotClash()
    {
        Assert.Equal(new KitPick(0x00, 0x00), KitPick.Default(0));
        Assert.Equal(new KitPick(0x3A, 0x3A), KitPick.Default(1));
        T358SpriteImage? image = Image();
        Skip.If(image is null, "Private T358 ROM not available.");
        Assert.False(KitPick.Clashes(image!, KitPick.Default(0).Field, KitPick.Default(1).Field));
    }
}
