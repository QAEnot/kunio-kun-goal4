using System.IO.Compression;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Content.Tests;

public sealed class StadiumArchiveTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("stadium-zip-").FullName;
    private string Zip => Path.Combine(_root, "arena.zip");
    private string Target => Path.Combine(_root, "destination");
    private string Music => Path.Combine(Target, "MyMusic", "music");

    private (StadiumFile, MusicTrack, NsfSource) Make()
    {
        string path = Path.Combine(_root, "demo.nsf");
        var data = new byte[150];
        "NESM\u001a\u0001\u0003\u0001"u8.CopyTo(data);
        File.WriteAllBytes(path, data);
        var source = NsfSource.Read(path);
        var track = new MusicTrack(source.Hash, 2, "Music", "Album", "Author", 51, false, 72, false, false);
        var mods = Path.Combine(_root, "source");
        new MusicLibrary(mods).Save(source, [track, track with { Number = 1 }]);
        var file = new StadiumFile
        {
            Author = "Иван", Description = "Городская арена\nНа берегу Волги",
            Name = "Арена", Music = track.Id, Ambience = new(true, 90, 43, 26),
            Weather = new(FieldSurface.Grass, 3, 2, 1, 0), Pattern = 2,
            Objects = [
                new(StadiumObjectKind.Animation, true, 10, 20, 10, 10, 1, 2)
                {
                    Animation = new(2, 1, [new(4, new byte[] { 1, 3 }), new(6, new byte[] { 4, 2 })],
                        ClipMode.PingPong, ClipTrigger.HomeGoal), Group = "Fans", Locked = true
                },
                new(StadiumObjectKind.Flag, true, 30, 20, 40, 30, 1, 2, "addon/team")
                    { Group = "Fans", Locked = true, Cloth = new() },
                new(StadiumObjectKind.Emblem, false, 12, 12, 24, 24, 1, 2, "classic/brazil")
            ]
        };
        file.Tiles[43] = 4;
        file.Field[0] = 32;
        file.Stands[123] = 28;
        StadiumArchive.Export(Zip, file, new MusicLibrary(mods),
            id => id == "addon/team" ? Enumerable.Repeat((byte)7, T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize).ToArray() : null);
        return (file, track, source);
    }

    [Fact]
    public void CleanInstallKeepsLayersSettingsCustomBadgeAndOnlyTheRequestedSong()
    {
        var (original, track, source) = Make();
        var archive = StadiumArchive.Read(Zip);
        var preview = archive.Preview();
        Assert.True(preview.Matches("ивАН"));
        Assert.True(preview.Matches("Арена"));
        Assert.True(preview.Matches("ВОЛГИ"));
        Assert.False(preview.Matches("Пропуск"));
        preview.Tiles[43] = 15;
        Assert.Null(original.Objects[1].Badge);
        Assert.Equal(track, archive.Track);
        Assert.False(Directory.Exists(Target));
        File.Delete(Zip); // confirmation uses the checked snapshot
        var imported = new StadiumLibrary(Target).Import(archive);
        Assert.NotEqual(original.Id, imported.Id);
        var file = Assert.Single(new StadiumLibrary(Target).Designs);
        Assert.Equal((original.Name, original.Music, original.Pattern, original.Weather, original.Sound),
            (file.Name, file.Music, file.Pattern, file.Weather, file.Sound));
        Assert.Equal((4, 32, 28), ((int)file.Tiles[43], (int)file.Field[0], (int)file.Stands[123]));
        Assert.Equal((original.Author, original.Description), (file.Author, file.Description));
        var clip = file.Objects[0].Animation!;
        Assert.Equal((ClipMode.PingPong, ClipTrigger.HomeGoal, 6), (clip.Mode, clip.Trigger, clip.Frames[1].Ticks));
        Assert.Equal(new byte[] { 4, 2 }, clip.Frames[1].Pixels.ToArray());
        var flag = file.Objects[1];
        Assert.True(flag.Locked);
        Assert.Equal("Fans", flag.Group);
        Assert.Equal(7, flag.ResolveBadge(_ => null)![0]);
        Assert.Null(file.Objects[2].Badge);
        var music = new MusicLibrary(Target);
        Assert.Equal(track, Assert.Single(music.Tracks).Value);
        Assert.Equal(source.Data, music.Read(track));
        StadiumArchive.Export(Zip, file, music, _ => null);
        Assert.Equal(3, StadiumArchive.Read(Zip).Layers);
    }

    [Fact]
    public void RepeatImportKeepsLocalMixAndAssignments()
    {
        var (_, track, source) = Make();
        var archive = StadiumArchive.Read(Zip);
        var local = track with { Name = "My sound", Volume = 20 };
        new MusicLibrary(Target).Save(source, [local]);
        var stadiums = new StadiumLibrary(Target);
        var first = stadiums.Import(archive);
        stadiums.Assign("", first.Id);
        Assert.Equal("Арена (2)", stadiums.Import(archive).Name);
        Assert.Equal("Арена (3)", stadiums.Import(archive).Name);
        Assert.Equal(first.Id, new StadiumLibrary(Target).For()!.Id);
        Assert.Equal(local, Assert.Single(new MusicLibrary(Target).Tracks).Value);
    }

    [Fact]
    public void NoMusicAndLongUnicodeName()
    {
        var file = new StadiumFile { Name = new string('A', 35) + "🌟123" };
        StadiumArchive.Export(Zip, file, new MusicLibrary(_root), _ => null);
        var archive = StadiumArchive.Read(Zip);
        var stadiums = new StadiumLibrary(Target);
        Assert.Equal("", stadiums.Import(archive).Music);
        Assert.Equal(new string('A', 35) + " (2)", stadiums.Import(archive).Name);
        Assert.False(Directory.Exists(Music));
    }

    [Theory]
    [InlineData("stadium.nsf")]
    [InlineData("stadium.json")]
    [InlineData("manifest.json")]
    [InlineData("../outside")]
    [InlineData("duplicate")]
    [InlineData("oversized")]
    public void RejectsAlteredMissingOrUnexpectedEntries(string name)
    {
        Make();
        using (var zip = ZipFile.Open(Zip, ZipArchiveMode.Update))
        {
            if (name == "duplicate") zip.CreateEntry("stadium.nsf");
            else if (name == "oversized")
            {
                zip.GetEntry("stadium.nsf")!.Delete();
                using var output = zip.CreateEntry("stadium.nsf").Open();
                output.Write(new byte[1048577]);
            }
            else if (name == "../outside")
            {
                zip.GetEntry("stadium.json")!.Delete();
                zip.CreateEntry(name);
            }
            else
            {
                using var entry = zip.GetEntry(name)!.Open();
                entry.Position = entry.Length - 1;
                entry.WriteByte(11);
            }
        }
        var failure = Record.Exception(() => StadiumArchive.Read(Zip));
        Assert.True(failure is InvalidDataException or System.Text.Json.JsonException);
        Assert.False(Directory.Exists(Target));
    }

    [Fact]
    public void FailedMusicWriteRollsBackNewFiles()
    {
        Make();
        Directory.CreateDirectory(Path.Combine(Music, "tracks.json"));
        var stadiums = new StadiumLibrary(Target);
        var archive = StadiumArchive.Read(Zip);
        var failure = Record.Exception(() => stadiums.Import(archive));
        Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.Empty(stadiums.Designs);
        Assert.Empty(Directory.GetFiles(Target, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void MissingDependenciesDoNotReplaceLastExport()
    {
        var (file, _, _) = Make();
        var saved = File.ReadAllBytes(Zip);
        var empty = new MusicLibrary(Target);
        Assert.Throws<InvalidDataException>(() => StadiumArchive.Export(Zip, file, empty, _ => null));
        Assert.Throws<InvalidDataException>(() => StadiumArchive.Export(Zip, file with { Objects = [] }, empty, _ => null));
        Assert.Equal(saved, File.ReadAllBytes(Zip));
    }

    [Fact]
    public void CreditsAreOptionalBoundedAndMultiline()
    {
        var library = new StadiumLibrary(Target);
        var old = new StadiumFile { Name = "Legacy" };
        library.Save(old);
        var path = Directory.GetFiles(Target, "*.stadium.json", SearchOption.AllDirectories).Single();
        var legacy = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        legacy.Remove("Author");
        legacy.Remove("Description");
        File.WriteAllText(path, legacy.ToJsonString());
        var loaded = Assert.Single(new StadiumLibrary(Target).Designs);
        Assert.Equal(("", ""), (loaded.Author, loaded.Description));
        library.Save(old with { Author = new string('A', 64), Description = new string('B', 499) + "\n" });
        Assert.Throws<InvalidDataException>(() => library.Save(old with { Author = "two\nlines" }));
        Assert.Throws<InvalidDataException>(() => library.Save(old with { Author = new string('x', 65) }));
        Assert.Throws<InvalidDataException>(() => library.Save(old with { Description = "\0" }));
        Assert.Throws<InvalidDataException>(() => library.Save(old with { Description = new string('x', 501) }));
    }

    public void Dispose() => Directory.Delete(_root, true);
}
