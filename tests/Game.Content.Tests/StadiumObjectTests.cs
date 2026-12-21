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
    public void PictureKeepsTransparencyAndScalesFromItsOwnSource()
    {
        byte[] source = [0, 64, 15, 2, 1, 0];
        var item = Sign with { Kind = StadiumObjectKind.Picture, Width = 6, Height = 4,
            Picture = new StadiumPicture(3, 2, source) };
        Array.Clear(source);
        var layer = new byte[StadiumFile.StandWidth * StadiumFile.StandHeight];
        Array.Fill(layer, (byte)9);
        item.Draw(layer, PixelFont.Create(), _ => throw new InvalidOperationException());
        int top = item.Y * StadiumFile.StandWidth;
        Assert.Equal(new byte[] { 9, 9, 64, 64, 15, 15 }, layer.AsSpan(top, 6).ToArray());
        Assert.Equal(new byte[] { 2, 2, 1, 1, 9, 9 }, layer.AsSpan(top + 3 * StadiumFile.StandWidth, 6).ToArray());
        var small = item with { Width = 1, Height = 1, X = StadiumFile.StandWidth - 1 };
        small.Draw(layer, PixelFont.Create(), _ => null);
        Assert.Equal(1, layer[top + small.X]);
    }

    [Fact]
    public void LargeEmbeddedPictureRoundTripsWithoutAnExternalFile()
    {
        var pixels = new byte[StadiumFile.PitchWidth * StadiumFile.PitchHeight];
        pixels[^1] = 4;
        var item = Sign with { Kind = StadiumObjectKind.Picture, Stands = false,
            Picture = new StadiumPicture(StadiumFile.PitchWidth, StadiumFile.PitchHeight, pixels) };
        var file = new StadiumFile { Name = "Large", Objects = [item, item with { X = 100 }] };
        var lib = new StadiumLibrary(_root.FullName);
        lib.Save(file);
        Assert.Single(Directory.GetFiles(_root.FullName, "*", SearchOption.AllDirectories));
        var loaded = Assert.Single(new StadiumLibrary(_root.FullName).Designs);
        Assert.Equal(pixels, loaded.Objects[0].Picture!.Pixels.ToArray());
        Assert.Equal(100, loaded.Objects[1].X);
        Assert.Equal(4, loaded.Objects[1].Picture!.Pixels.Span[^1]);
    }

    [Fact]
    public void BrokenEmbeddedDataIsReportedAndOtherDesignsStillLoad()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var item = Sign with { Kind = StadiumObjectKind.Picture, Picture = new StadiumPicture(1, 1, new byte[] { 1 }) };
        lib.Save(new StadiumFile { Name = "Broken", Objects = [item] });
        string path = Directory.GetFiles(_root.FullName, "*.stadium.json", SearchOption.AllDirectories).Single();
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        json["Objects"]![0]!["Picture"]!["Pixels"] = Convert.ToBase64String(new byte[] { 65 });
        File.WriteAllText(path, json.ToJsonString());
        lib.Save(new StadiumFile { Name = "Good" });
        var loaded = new StadiumLibrary(_root.FullName);
        Assert.Single(loaded.Errors);
        Assert.Equal("Good", Assert.Single(loaded.Designs).Name);
    }

    [Fact]
    public void InvalidPicturesAreRejectedBeforeSaving()
    {
        Assert.Throws<InvalidDataException>(() => new StadiumPicture(1, 1, new byte[] { 0 }));
        Assert.Throws<InvalidDataException>(() => new StadiumPicture(3, 2, new byte[] { 1 }));
        Assert.Throws<InvalidDataException>(() => new StadiumPicture(int.MaxValue, 2, new byte[] { 1 }));
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "Bad" };
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [Sign with { Kind = StadiumObjectKind.Picture }] }));
        var picture = new StadiumPicture(1, 1, new byte[] { 64 });
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [Sign with { Picture = picture }] }));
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
