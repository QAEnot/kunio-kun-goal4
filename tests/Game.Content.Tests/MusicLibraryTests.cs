using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

public sealed class MusicLibraryTests : IDisposable
{
    private readonly string _mods = Directory.CreateTempSubdirectory("music-").FullName;

    private string Header()
    {
        string path = Path.Combine(_mods, "in.nsf");
        var bytes = new byte[129];
        "NESM\u001a\u0001\u0003\u0001"u8.CopyTo(bytes);
        "Album"u8.CopyTo(bytes.AsSpan(14));
        "Author"u8.CopyTo(bytes.AsSpan(46));
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void OneSourceTwoSongsRenameAndRemove()
    {
        var src = NsfSource.Read(Header());
        Assert.Equal(("Album", "Author", 3), (src.Title, src.Author, src.Count));
        var first = new MusicTrack(src.Hash, 1, "First", src.Title, src.Author);
        var third = first with { Number = 3, Name = "Third", Random = false };
        new MusicLibrary(_mods).Save(src, [first, third]);
        var library = new MusicLibrary(_mods);
        Assert.Empty(library.Errors);
        Assert.Equal(2, library.Tracks.Count);
        Assert.Single(Directory.GetFiles(Path.Combine(_mods, "MyMusic"), "*.nsf", SearchOption.AllDirectories));
        Assert.Empty(ModSet.Folders(_mods, null));
        Assert.Equal(src.Data, library.Read(third));
        library.Save(null, [third with { Name = "New" }], first.Id);
        var only = Assert.Single(new MusicLibrary(_mods).Tracks);
        Assert.Equal(third.Id, only.Key);
        Assert.Equal("New", only.Value.Name);
        Assert.False(only.Value.Random);
    }

    [Fact]
    public void RejectsWrongTrackChangedSourceAndMissingSong()
    {
        var src = NsfSource.Read(Header());
        var track = new MusicTrack(src.Hash, 1, "Track", "", "");
        var library = new MusicLibrary(_mods);
        Assert.Throws<InvalidDataException>(() => library.Save(src, [track with { Number = 4 }]));
        library.Save(src, [track]);
        library = new MusicLibrary(_mods);
        string file = Directory.GetFiles(Path.Combine(_mods, "MyMusic"), "*.nsf", SearchOption.AllDirectories).Single();
        File.AppendAllText(file, "changed");
        Assert.Throws<InvalidDataException>(() => library.Read(track));
        File.Delete(file);
        Assert.Empty(new MusicLibrary(_mods).Tracks);
    }

    [Fact]
    public void NeverOverwritesAnUnreadableIndex()
    {
        string dir = Directory.CreateDirectory(Path.Combine(_mods, "MyMusic", "music")).FullName;
        string path = Path.Combine(dir, "tracks.json");
        File.WriteAllText(path, "[null]");
        var library = new MusicLibrary(_mods);
        Assert.NotEmpty(library.Errors);
        Assert.Throws<InvalidDataException>(() => library.Save(null, []));
        Assert.Equal("[null]", File.ReadAllText(path));
    }

    [Fact]
    public void FolderImportUsesOnlyAdjacentMetadataAndKeepsEdits()
    {
        var path = Header();
        File.WriteAllText(Path.ChangeExtension(path, ".m3u"),
            "other.nsf::NSF,1,Ignore\nin.nsf::NSF,2,Album - Author - Goal\\, again,0:01:25.185,,\n");
        File.WriteAllText(Path.Combine(_mods, "bad.nsf"), "bad");
        var result = NsfCollection.Import(_mods, new MusicLibrary(_mods));
        Assert.Single(result.Errors);
        Assert.Equal(3, result.Added);
        var library = new MusicLibrary(_mods);
        var track = Assert.Single(library.Tracks.Values.Where(t => t.Visible));
        Assert.Equal(("Goal, again", 86, true), (track.Name, track.Seconds, track.Random));
        library.Save(null, [track with { Name = "My title" }]);
        Assert.Equal(0, NsfCollection.Import(_mods, library).Added);
        Assert.Equal("My title", new MusicLibrary(_mods).Tracks[track.Id].Name);
    }

    [Fact]
    public void ReleaseCollectionCoexistsWithPersonalOverrides()
    {
        var source = NsfSource.Read(Header());
        var first = new MusicTrack(source.Hash, 1, "First", "", "");
        var other = first with { Number = 2, Name = "Second" };
        new MusicLibrary(_mods).Save(source, [first, other]);
        Directory.Move(Path.Combine(_mods, "MyMusic"), Path.Combine(_mods, "KunioMusic"));
        var library = new MusicLibrary(_mods);
        Assert.False(library.Owned(first.Id));
        Assert.Empty(ModSet.Folders(_mods, null));
        library.Save(source, [first with { Name = "Personal mix" }]);
        var merged = new MusicLibrary(_mods);
        Assert.Empty(merged.Errors);
        Assert.Equal(2, merged.Tracks.Count);
        Assert.Equal("Personal mix", merged.Tracks[first.Id].Name);
        Assert.True(merged.Owned(first.Id));
        Assert.False(merged.Owned(other.Id));
        Assert.Equal(source.Data, merged.Read(other));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    [InlineData(129)]
    [InlineData(1048577)]
    public void RejectsInvalidInput(int length)
    {
        string path = Header();
        File.WriteAllBytes(path, new byte[length]);
        Assert.Throws<InvalidDataException>(() => NsfSource.Read(path));
    }

    public void Dispose() => Directory.Delete(_mods, true);
}
