using System.Text.Json.Nodes;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Content.Tests;

public sealed class StadiumObjectTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("stadium-parts-");
    private static readonly StadiumObject Sign = new(StadiumObjectKind.Banner, true, 0, 144, 256, 48, 2, 3, Text: "ВПЕРЁД!");
    public void Dispose() => _root.Delete(true);

    [Fact]
    public void OldDesignRemainsEditableAndObjectsSurviveCopyAndReload()
    {
        var lib = new StadiumLibrary(_root.FullName);
        lib.Save(new StadiumFile { Name = "Pitch" });
        string path = Directory.GetFiles(_root.FullName, "*.stadium.json", SearchOption.AllDirectories).Single();
        var legacy = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        legacy.Remove("Objects");
        File.WriteAllText(path, legacy.ToJsonString());
        lib = new StadiumLibrary(_root.FullName);
        var file = Assert.Single(lib.Designs);
        Assert.Empty(file.Objects);
        file = file with { Objects = [Sign, Sign with { Kind = StadiumObjectKind.Flag, X = 256 }] };
        lib.Save(file);
        var copy = file.Copy();
        copy.Objects[0] = Sign with { X = 64 };
        Assert.Equal(Sign, file.Objects[0]);
        Assert.Equal(file.Objects, Assert.Single(new StadiumLibrary(_root.FullName).Designs).Objects);
    }

    [Fact]
    public void MalformedObjectsAreRejectedBeforeWrite()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "Pitch" };
        foreach (var item in new[] { Sign with { X = -1 }, Sign with { Y = int.MaxValue }, Sign with { Width = 0 },
            Sign with { Height = 97 }, Sign with { Primary = 0 }, Sign with { Secondary = 65 },
            Sign with { Text = null! }, Sign with { Kind = (StadiumObjectKind)42 }, Sign with { Kind = StadiumObjectKind.Emblem } })
            Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [item] }));
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = Enumerable.Repeat(Sign, StadiumFile.MaxObjects + 1).ToArray() }));
        Assert.Empty(lib.Designs);
    }

    [Fact]
    public void TransparencyAndOrderingKeepPaintUnderTheBadge()
    {
        var pixels = new byte[StadiumFile.StandWidth * StadiumFile.StandHeight];
        var font = PixelFont.Create();
        Sign.Draw(pixels, font, _ => null);
        int start = Sign.Y * StadiumFile.StandWidth;
        Assert.Equal(0, pixels[start - 1]);
        Assert.Equal(3, pixels[start]);
        Assert.Equal(2, pixels[start + StadiumFile.StandWidth + 1]);
        Assert.Contains((byte)3, pixels.AsSpan(start + 24 * StadiumFile.StandWidth + 1, 254).ToArray());
        var item = Sign with { Kind = StadiumObjectKind.Emblem, Team = "mod/foo", Width = 28, Height = 28 };
        var badge = new byte[T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize];
        badge[2] = 17;
        item.Draw(pixels, font, key => key == item.Team ? badge : null);
        Assert.Equal(3, pixels[start]);
        Assert.Equal(17, pixels[start + 1]);
        item.Draw(pixels, font, _ => null);
        Assert.Equal(17, pixels[start + 1]);
        Sign.Draw(pixels, font, _ => null);
        Assert.Equal(3, pixels[start + 1]);
    }

    [Theory]
    [InlineData(StadiumObjectKind.Fans)]
    [InlineData(StadiumObjectKind.Flag)]
    public void DecorationUsesBothColoursAndRespectsBounds(StadiumObjectKind kind)
    {
        var pixels = new byte[StadiumFile.StandWidth * StadiumFile.StandHeight];
        var item = Sign with { Kind = kind, X = 12, Y = 4, Width = 56, Height = 42 };
        item.Draw(pixels, PixelFont.Create(), _ => null);
        Assert.Contains(item.Primary, pixels);
        Assert.Contains(item.Secondary, pixels);
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i] != 0)
            {
                Assert.InRange(i % StadiumFile.StandWidth, 12, 67);
                Assert.InRange(i / StadiumFile.StandWidth, 4, 45);
            }
    }
}
