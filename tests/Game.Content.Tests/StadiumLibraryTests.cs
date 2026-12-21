using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.Tests;

public sealed class StadiumLibraryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("stadium-");
    public void Dispose() => _root.Delete(true);

    [Fact]
    public void SaveCopyAssignReloadAndFallBack()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var first = new StadiumFile { Name = "Север", Music = "my-anthem", Pattern = 2,
            Weather = new StadiumWeather(FieldSurface.Sand, 1, 4, 3, 0) };
        first.Field[^1] = 64;
        first.Colours[4] = 12;
        first.Stands[1] = 1;
        first.Tiles[^1] = 64;
        lib.Save(first);
        var second = first.Copy() with { Name = "South", Id = Guid.NewGuid() };
        second.Field[^1] = 13;
        second.Tiles[^1] = 15;
        lib.Save(second);
        lib.Assign("", first.Id);
        lib.Assign("mod/home", second.Id);
        lib = new StadiumLibrary(_root.FullName);
        Assert.Empty(lib.Errors);
        Assert.Equal(2, lib.Designs.Count);
        Assert.Equal(13, lib.For("mod/home")!.Field[^1]);
        var file = lib.For("classic/brazil")!;
        Assert.Equal(first.Field, file.Field);
        Assert.Equal(first.Stands, file.Stands);
        Assert.Equal(64, file.Tiles[^1]);
        Assert.Equal(15, lib.For("mod/home")!.Tiles[^1]);
        Assert.Equal(first.Colours, file.Colours);
        Assert.Equal(first.Weather, file.Weather);
        Assert.Equal(2, file.Pattern);
        Assert.Equal(first.Music, file.Music);
        lib.Remove(second.Id);
        Assert.Equal(first.Id, new StadiumLibrary(_root.FullName).For("mod/home")!.Id);
        lib.Assign("", null);
        Assert.Null(new StadiumLibrary(_root.FullName).For("mod/home"));
    }

    [Fact]
    public void InvalidEditNeverReplacesSavedDesign()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "North" };
        lib.Save(file);
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Name = "north", Id = Guid.NewGuid() }));
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Field = new byte[1] }));
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Pattern = 4 }));
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Weather = new StadiumWeather(FieldSurface.Grass, 5, 0, 0, 0) }));
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Tiles = new byte[1] }));
        file.Tiles[^1] = 65;
        Assert.Throws<InvalidDataException>(() => lib.Save(file));
        file.Tiles[^1] = 0;
        file.Stands[^1] = 65;
        Assert.Throws<InvalidDataException>(() => lib.Save(file));
        Assert.Equal(0, Assert.Single(new StadiumLibrary(_root.FullName).Designs).Stands[^1]);
    }

    [Fact]
    public void BrokenFilesAreIsolatedAndPreserved()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "Good" };
        lib.Save(file);
        string folder = Path.Combine(_root.FullName, "Stadiums");
        File.WriteAllText(Path.Combine(folder, "bad.stadium.json"), "{}");
        File.WriteAllText(Path.Combine(folder, "selection.json"), "!");
        lib = new StadiumLibrary(_root.FullName);
        Assert.Equal(2, lib.Errors.Count);
        Assert.Equal(file.Id, Assert.Single(lib.Designs).Id);
        Assert.Throws<InvalidDataException>(() => lib.Assign("", file.Id));
        Assert.Equal("!", File.ReadAllText(Path.Combine(folder, "selection.json")));
    }
}
