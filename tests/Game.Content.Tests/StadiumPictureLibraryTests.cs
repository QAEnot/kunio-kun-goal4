using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

public sealed class StadiumPictureLibraryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("stadium-library-");
    public void Dispose() => _root.Delete(true);

    private static StadiumPicture Logo(byte colour = 64) => new(2, 1, new byte[] { 0, colour });

    [Fact]
    public void ImportDeduplicatesByDimensionsAndPixelsAndResolvesNameConflicts()
    {
        var library = new StadiumPictureLibrary(_root.FullName);
        var original = library.Add("Север", Logo());
        Assert.Equal(original.Id, library.Add("Другой файл", Logo()).Id);
        Assert.Equal("север (2)", library.Add("север", Logo(5)).Name);
        Assert.Equal("Север (3)", library.Add("Север", new StadiumPicture(1, 2, new byte[] { 0, 64 })).Name);
        var loaded = new StadiumPictureLibrary(_root.FullName);
        Assert.Empty(loaded.Errors);
        Assert.Equal(3, loaded.Entries.Count);
        Assert.Equal(original.Id, loaded.Add("Same", Logo()).Id);
    }

    [Fact]
    public void RenameKeepsIdentityAndDoesNotUseNamesAsPaths()
    {
        var library = new StadiumPictureLibrary(_root.FullName);
        var entry = library.Add("Original", Logo());
        library.Add("Taken", Logo(2));
        Assert.Throws<InvalidDataException>(() => library.Rename(entry.Id, "taken"));
        Assert.Throws<InvalidDataException>(() => library.Rename(entry.Id, " "));
        library.Rename(entry.Id, "../Club");
        var loaded = new StadiumPictureLibrary(_root.FullName);
        Assert.Equal("../Club", loaded.Entries.Single(e => e.Id == entry.Id).Name);
        Assert.True(File.Exists(Path.Combine(_root.FullName, "Stadiums", "Pictures", $"{entry.Id:N}.picture.json")));
    }

    [Fact]
    public void DamagedFileAndUnrelatedFilesStayUntouched()
    {
        var library = new StadiumPictureLibrary(_root.FullName);
        var good = library.Add("Good", Logo());
        string folder = Path.Combine(_root.FullName, "Stadiums", "Pictures");
        var badId = Guid.NewGuid();
        string badFile = Path.Combine(folder, $"{badId:N}.picture.json");
        File.WriteAllText(badFile, "{");
        File.WriteAllText(Path.Combine(folder, "unknown.json"), "{}");
        var loaded = new StadiumPictureLibrary(_root.FullName);
        Assert.Single(loaded.Errors);
        Assert.Equal(good.Id, Assert.Single(loaded.Entries).Id);
        loaded.Remove(badId);
        Assert.Equal("{", File.ReadAllText(badFile));
        Assert.Empty(new StadiumLibrary(_root.FullName).Designs);
    }

    [Fact]
    public void DeleteLeavesBothStadiumsIndependentWithDifferentLayerSizes()
    {
        var library = new StadiumPictureLibrary(_root.FullName);
        var pixels = new byte[1024 * 368];
        Array.Fill(pixels, (byte)42);
        var original = library.Add("Large", new StadiumPicture(1024, 368, pixels));
        var stadiums = new StadiumLibrary(_root.FullName);
        foreach (bool stands in new[] { false, true })
        {
            var image = original.Picture.FitInside(stands ? 512 : 1024, stands ? 240 : 368);
            Assert.Equal(stands ? 512 : 1024, image.Width);
            Assert.Equal(stands ? 184 : 368, image.Height);
            var part = new StadiumObject(StadiumObjectKind.Picture, stands, 0, 0, 128, 46, 1, 1) { Picture = image };
            stadiums.Save(new StadiumFile { Name = stands ? "South" : "North", Objects = [part] });
        }
        library.Remove(original.Id);
        Assert.Empty(new StadiumPictureLibrary(_root.FullName).Entries);
        stadiums = new StadiumLibrary(_root.FullName);
        Assert.Equal(2, stadiums.Designs.Count);
        foreach (var file in stadiums.Designs)
            Assert.Equal(42, Assert.Single(file.Objects).Picture!.Pixels.Span[^1]);
    }

    [Fact]
    public void TallPictureFitsHeightAndPreservesOriginalSource()
    {
        var picture = new StadiumPicture(1, 360, Enumerable.Repeat((byte)2, 360).ToArray());
        var scaled = picture.FitInside(512, 240);
        Assert.Equal(1, scaled.Width);
        Assert.Equal(240, scaled.Height);
        Assert.Equal(360, picture.Height);
        Assert.Same(picture, picture.FitInside(1024, 368));
    }
}
