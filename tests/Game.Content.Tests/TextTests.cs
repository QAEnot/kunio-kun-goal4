using System.Text;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;

namespace Kunio.Game.Content.Tests;

/// <summary>E15.a: text tables, the built-in RU/EN text and the fallback.</summary>
public sealed class TextTests
{
    private static byte[] Json(string text) => Encoding.UTF8.GetBytes(text);

    private static TextTable Table(string language, string strings, string? name = null) =>
        TextTable.Parse(Json($"{{\"language\":\"{language}\",\"name\":\"{name ?? language}\",\"strings\":{{{strings}}}}}"), "test", $"text/{language}.json");

    private static PackValidationException Fails(string json, PackError code, string path = "text/xx.json")
    {
        var e = Assert.Throws<PackValidationException>(() => TextTable.Parse(Json(json), "test", path));
        Assert.True(e.Code == code, $"expected {code}, got {e.Code}: {e.Message}");
        return e;
    }

    [Fact]
    public void BuiltInTextHasEnglishAndRussianWithTheSameIds()
    {
        IReadOnlyList<TextTable> tables = Strings.BuiltIn;
        Assert.Equal(new[] { "en", "ru" }, tables.Select(t => t.Language));
        TextTable en = tables[0], ru = tables[1];
        Assert.Equal(("English", "Русский"), (en.Name, ru.Name));
        Assert.Empty(en.Strings.Keys.Except(ru.Strings.Keys));
        Assert.Empty(ru.Strings.Keys.Except(en.Strings.Keys));
        // Placeholders agree between the languages.
        foreach (string id in en.Strings.Keys)
            Assert.True(Placeholders(en.Strings[id]).SequenceEqual(Placeholders(ru.Strings[id])), id);
    }

    /// <summary>E15.c: every text id the client names (string literals in godot/Scripts and src) is in the tables, and the id families
    /// built from numbers are complete.</summary>
    [Fact]
    public void EveryIdTheCodeNamesIsInTheTables()
    {
        TextTable en = Strings.BuiltIn[0];
        var prefixes = en.Strings.Keys.Select(k => k[..k.IndexOf('.')]).ToHashSet(StringComparer.Ordinal);
        string root = Kunio.Nes.Oracle.LocalAssets.RepositoryRoot;
        var literal = new System.Text.RegularExpressions.Regex(@"""([a-z0-9_]+(?:\.[a-z0-9_]+)+)""");
        var missing = new List<string>();
        int named = 0;
        foreach (string dir in new[] { "godot/Scripts", "src" })
            foreach (string file in Directory.EnumerateFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
                foreach (System.Text.RegularExpressions.Match m in literal.Matches(File.ReadAllText(file)))
                {
                    string id = m.Groups[1].Value;
                    if (!prefixes.Contains(id[..id.IndexOf('.')]) || id.EndsWith(".", StringComparison.Ordinal)) continue;
                    named++;
                    if (!en.Strings.ContainsKey(id)) missing.Add($"{Path.GetRelativePath(root, file)}: {id}");
                }
        Assert.True(missing.Count == 0, "ids not in the tables: " + string.Join("; ", missing.Distinct()));
        Assert.True(named > 150, $"only {named} ids found in the code");
        // Families built from numbers: teams 0-13, puddle levels 0-5, tunes 0-7, cup rounds 0-3.
        foreach (string id in Enumerable.Range(0, 14).Select(i => $"team.{i}").Concat(Enumerable.Range(0, 6).Select(i => $"forecast.level{i}"))
                     .Concat(Enumerable.Range(0, 8).Select(i => $"music.tune{i}"))
                     .Concat(Enumerable.Range(0, 4).Select(i => $"career.round{i}")))
            Assert.True(en.Strings.ContainsKey(id), id);
    }

    private static IEnumerable<string> Placeholders(string text) =>
        System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x);

    [Fact]
    public void StringsShowTheLanguageAndFallBackToEnglishThenTheId()
    {
        Strings ru = Strings.Create("ru", new[] { Table("en", "\"test.only-en\":\"Only English\"") });
        Assert.Equal("ru", ru.Language);
        Assert.Equal("Настройки", ru["options.title"]);
        Assert.Equal("Only English", ru["test.only-en"]);
        Assert.False(ru.Has("test.only-en"));
        Assert.Equal("no.such.id", ru["no.such.id"]);
        Assert.Equal("Options", ru.WithLanguage("en")["options.title"]);
        Assert.Equal("en", Strings.Create("xx")["options.title"] == "Options" ? "en" : "?");
        Assert.Equal("en", Strings.Create(null).Language);
    }

    [Fact]
    public void FormatFillsPlaceholders()
    {
        Strings ru = Strings.Create("ru");
        Assert.Equal("Пульт 2 · Вверх", ru.Format("options.controls.rebind_key", 2, ru["button.up"]));
        Assert.Equal("Pad 3", ru.WithLanguage("en").Format("options.controls.pad", 3));
        Strings broken = Strings.Create("en", new[] { Table("en", "\"test.broken\":\"{x}\"") });
        Assert.Equal("{x}", broken.Format("test.broken", 1));
    }

    [Fact]
    public void LaterTablesChangeIdsAndAddLanguages()
    {
        Strings s = Strings.Create("de", new[]
        {
            Table("ru", "\"options.title\":\"Опции\"", "Русский"),
            Table("de", "\"options.title\":\"Einstellungen\"", "Deutsch"),
            Table("ru", "\"common.back\":\"Обратно\"", "Русский"),
        });
        Assert.Equal("Einstellungen", s["options.title"]);
        Assert.Equal("Back", s["common.back"]);                                // not in German: English
        Assert.Equal(new[] { ("en", "English"), ("de", "Deutsch"), ("ru", "Русский") }, s.Languages);
        Strings ru = s.WithLanguage("ru");
        Assert.Equal(("Опции", "Обратно", "Звук"), (ru["options.title"], ru["common.back"], ru["options.tab.audio"]));
    }

    [Fact]
    public void InvalidTablesAreRejected()
    {
        Fails("[]", PackError.ManifestInvalid);
        Fails("{\"language\":\"xx\",\"name\":\"X\",\"strings\":{},\"extra\":1}", PackError.UnknownField);
        Fails("{\"language\":\"Russian\",\"name\":\"X\",\"strings\":{}}", PackError.InvalidValue);
        Fails("{\"language\":\"ru\",\"name\":\"X\",\"strings\":{}}", PackError.InvalidValue);              // path says xx
        Fails("{\"language\":\"xx\",\"name\":\"\",\"strings\":{}}", PackError.InvalidValue);
        Fails("{\"language\":\"xx\",\"name\":\"X\"}", PackError.ManifestInvalid);
        Fails("{\"language\":\"xx\",\"name\":\"X\",\"strings\":{\"Bad Id\":\"a\"}}", PackError.InvalidValue);
        Fails("{\"language\":\"xx\",\"name\":\"X\",\"strings\":{\"a.b\":1}}", PackError.InvalidValue);
        Fails("{\"language\":\"xx\",\"name\":\"X\",\"strings\":{\"a.b\":\"tab\\there\"}}", PackError.InvalidValue);
        Fails("{\"language\":\"xx\",\"name\":\"X\",\"strings\":{\"a.b\":\"x\",\"a.b\":\"y\"}}", PackError.InvalidValue);
        Fails("{\"language\":\"xx\",\"name\":\"X\",\"strings\":{\"a\":\"" + new string('x', TextTable.MaxTextLength + 1) + "\"}}", PackError.InvalidValue);
        Fails("{not json", PackError.ManifestInvalid);
        Assert.Equal("two\nlines", TextTable.Parse(Json("{\"language\":\"xx\",\"name\":\"X\",\"strings\":{\"a\":\"two\\nlines\"}}"), "t", "text/xx.json").Strings["a"]);
    }
}
