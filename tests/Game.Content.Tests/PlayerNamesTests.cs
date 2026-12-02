using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests;

/// <summary>E14.h.3: the players' names of T358, read from the developer's private T358 ROM into the local pack.</summary>
public sealed class PlayerNamesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kunio-names-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static byte[] T358()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        return File.ReadAllBytes(path);
    }

    [Theory]
    [InlineData(0x80, '0')]
    [InlineData(0x89, '9')]
    [InlineData(0xA0, 'А')]
    [InlineData(0xBF, 'Я')]
    [InlineData(0xC0, 'а')]
    [InlineData(0xDF, 'ю')]
    [InlineData(0xEF, 'я')]
    public void BytesAreTheFontsTiles(byte b, char c) => Assert.Equal(c, T358Names.Char(b));

    [Fact]
    public void OtherBytesAreNotLetters()
    {
        Assert.Null(T358Names.Char(0x02));
        Assert.Null(T358Names.Char(0xA6));                                      // the dots of Ё, not a letter
        Assert.Null(T358Names.Char(0x90));                                      // a card number
    }

    /// <summary>Names as the T358 tactics screen shows them (run, tasks/E14-new-ui/h-lineup-screen/NOTES.md) and a few of every team.</summary>
    [SkippableFact]
    public void ExtractsEveryTeamsSixNames()
    {
        IReadOnlyList<string[]> names = T358Names.Extract(T358());
        Assert.Equal(T358Names.Teams, names.Count);
        Assert.Equal(new[] { "Кунио", "Ерицунэ", "Саджи", "Хорибата", "Ивакабэ", "Гэнэй" }, names[0]);
        Assert.Equal("Угаджин", names[1][0]);                                   // Japan 2: cards 7-12
        Assert.Equal("Карлос", names[1][5]);
        Assert.Equal("Рафаэль", names[2][0]);                                   // Italy
        Assert.Equal("Чон Иль У", names[13][0]);                                // Korea: three words
        Assert.Contains(' ', names[4][0]);                                      // a name with a space (Argentina's first)
        Assert.Contains(names.SelectMany(n => n), n => n.Contains('я'));        // $EF
        Assert.All(names.SelectMany(n => n), n => Assert.InRange(n.Length, 2, 12));
        Assert.Throws<ArgumentException>(() => T358Names.Extract(new byte[16]));
    }

    [Theory]
    [InlineData("Кунио", "Kunio")]
    [InlineData("Хорибата", "Khoribata")]
    [InlineData("Джузеппе", "Dzhuzeppe")]
    [InlineData("Ен Док", "En Dok")]
    public void TransliteratesForEnglish(string ru, string en) => Assert.Equal(en, T358Names.Transliterate(ru));

    [SkippableFact]
    public void TheBuilderPutsTheNamesIntoThePacksTextTables()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        byte[] t358 = T358();
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        string inventory = File.ReadAllText(Path.Combine(LocalAssets.RepositoryRoot, "data", "rom-ranges.json"));
        IReadOnlyList<PackFileEntry> files = ClassicPackBuilder.Build(image, inventory, _dir, null, t358);
        Assert.Equal(new[] { "text/en.json", "text/ru.json" }, files.Where(f => f.Kind == "text").Select(f => f.Path).OrderBy(p => p));
        ResolvedContent pack = ContentPack.LoadSet(_dir);
        Strings ru = Strings.Create("ru", pack.Text), en = Strings.Create("en", pack.Text);
        Assert.Equal("Кунио", ru[T358Names.Id(0, 0)]);
        Assert.Equal("Kunio", en[T358Names.Id(0, 0)]);
        Assert.Equal("Настройки", ru["options.title"]);                         // the built-in strings stay
    }
}
