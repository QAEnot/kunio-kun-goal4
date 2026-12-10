using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests.TeamFiles;

/// <summary>E7.j: team files, the registry and a mod team's match (docs/CONTENT_PACKS.md §3.5, §3.19).</summary>
public sealed class TeamRegistryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kunio-teams-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private string Classic()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string dir = Path.Combine(_root, "classic");
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        string inventory = File.ReadAllText(Path.Combine(LocalAssets.RepositoryRoot, "data", "rom-ranges.json"));
        ClassicPackBuilder.Build(image, inventory, dir);
        return dir;
    }

    private string Mod(string id, params (string Name, JsonObject Team)[] teams)
    {
        string dir = Path.Combine(_root, id);
        var files = new JsonArray();
        foreach ((string name, JsonObject team) in teams)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(team.ToJsonString());
            string path = $"teams/{name}.team.json";
            Directory.CreateDirectory(Path.Combine(dir, "teams"));
            File.WriteAllBytes(Path.Combine(dir, "teams", name + ".team.json"), bytes);
            files.Add(new JsonObject { ["path"] = path, ["kind"] = "team", ["sha256"] = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), ["size"] = bytes.Length });
        }
        var manifest = new JsonObject
        {
            ["format"] = 1, ["id"] = id, ["name"] = id, ["version"] = "1.0.0", ["kind"] = "mod", ["files"] = files,
            ["requires"] = new JsonArray(new JsonObject { ["id"] = "classic", ["version"] = ">=1.0.0 <2.0.0" }),
        };
        File.WriteAllText(Path.Combine(dir, "manifest.json"), manifest.ToJsonString());
        return dir;
    }

    private static JsonObject Names(string ru, string en) => new() { ["ru"] = ru, ["en"] = en };

    // Every field of a classic team, as an editor's template export writes it.
    private static JsonObject Full(TeamEntry e, string id)
    {
        TeamRecord r = e.Record;
        var characters = new JsonArray();
        int first = Kunio.Game.Core.Flow.Teams.FirstCharacter(e.ClassicIndex);
        for (int i = 0; i < 6; i++)
        {
            int row = first + i;
            characters.Add(new JsonObject
            {
                ["names"] = Names($"И{i}", $"P{i}"),
                ["hp"] = r.Roster(row, 0), ["speedClass"] = r.Roster(row, 1) & 3, ["contact"] = r.Roster(row, 2) & 3,
                ["aiClass"] = r.Roster(row, 2) >> 6, ["skills"] = r.Roster(row, 3),
                ["extra"] = new JsonArray(r.Roster(row, 1) & 0xFC, r.Roster(row, 2) & 0x3C),
                ["super"] = new JsonObject { ["id"] = $"0x{r.SuperId(row):X2}", ["power"] = r.SuperPower(row) },
            });
        }
        return new JsonObject
        {
            ["id"] = id, ["template"] = e.StableId, ["names"] = Names("Копия", "Copy"),
            ["behaviour"] = new JsonObject
            {
                ["aiSet"] = r.AiGroup, ["forceFormation1"] = r.ForceFormation1, ["scriptPose"] = r.ScriptPose,
                ["kickoffFlag"] = r.KickoffFlag != 0, ["carrierAi"] = new JsonArray(r.CarrierAi0, r.CarrierAi1),
            },
            ["environment"] = new JsonObject { ["stadium"] = r.Stadium, ["field"] = r.FieldGroup, ["weather"] = r.WeatherRow, ["music"] = r.Music },
            ["series"] = new JsonObject { ["points"] = 3 },
            ["palettes"] = new JsonArray(r.Palette0, r.Palette1),
            ["characters"] = characters,
        };
    }

    [SkippableFact]
    public void NetworkMatchRecordsComeFromTheRegistryByNumber()
    {
        // E7.m: a mod team picked by registry number plays its own record on its config side; left = the host's team.
        string classic = Classic();
        var wolves = new JsonObject { ["id"] = "wolves", ["template"] = "classic/brazil", ["names"] = Names("Волки", "Wolves"),
            ["behaviour"] = new JsonObject { ["aiSet"] = 1 } };
        ResolvedContent c = ContentPack.LoadSet(classic, Mod("demo", ("wolves", wolves)));
        TeamRegistry teams = c.Teams;
        Assert.Equal(Enumerable.Range(0, 14).Select(t => (byte)t).Append((byte)5).ToArray(), teams.Looks());
        Assert.Null(teams.MatchRecords(new MatchConfig(team0: 5, team1: 9), c.Rom, -1, -1));
        TeamEntry mod = teams.Entries[14];
        var config = new MatchConfig(team0: 5, team1: 9, hostTeam: 1);
        TeamRecord[] records = teams.MatchRecords(config, c.Rom, 14, -1)!;
        Assert.Equal(mod.Record.Canonical(), records[1].Canonical());                       // config team 0 is the right side here
        Assert.Equal(MatchStarter.Records(config, c.Rom)[0].Canonical(), records[0].Canonical());
        Assert.NotSame(mod.Record, records[1]);                                             // a copy: the match never changes the registry
        Assert.Throws<ArgumentOutOfRangeException>(() => teams.MatchRecords(config, c.Rom, 15, -1));
    }

    [SkippableFact]
    public void ClassicTeamsComeFirstByStableId()
    {
        ClassicPrgRom rom;
        ResolvedContent c = ContentPack.LoadSet(Classic());
        rom = c.Rom;
        Assert.Equal(14, c.Teams.Entries.Count);
        Assert.Equal("classic/japan-1", c.Teams.Entries[0].StableId);
        Assert.Equal("classic/korea", c.Teams.ClassicId(13));
        for (int t = 0; t < 14; t++)
        {
            TeamEntry e = c.Teams.Entries[t];
            Assert.True(e.IsClassic);
            Assert.Equal(TeamRecord.FromClassic(rom, Kunio.Game.Core.Flow.Teams.EngineTeam(t)).Canonical(), e.Record.Canonical());
            Assert.True(e.Record.KickoffFlag is 0 or TeamRegistry.KickoffBit, $"team {t}: kickoff flag {e.Record.KickoffFlag:X2}");
        }
    }

    [SkippableFact]
    public void EveryClassicTeamWrittenAsAFileGivesItsRecord()
    {
        string classic = Classic();
        TeamRegistry classicTeams = ContentPack.LoadSet(classic).Teams;
        var teams = classicTeams.Entries.Select((e, t) => ($"copy-{t}", Full(e, $"copy-{t}"))).ToArray();
        ResolvedContent c = ContentPack.LoadSet(classic, Mod("copies", teams));
        for (int t = 0; t < 14; t++)
        {
            TeamEntry copy = c.Teams.Find($"copies/copy-{t}")!;
            Assert.Equal(c.Teams.Entries[t].Record.Canonical(), copy.Record.Canonical());
            Assert.Equal(t, copy.ClassicIndex);
            Assert.False(copy.IsClassic);
            Assert.Equal("P2", copy.PlayerNames[2]!["en"]);
        }
        Assert.Equal(28, c.Teams.Entries.Count);
        Assert.Equal("copies/copy-0", c.Teams.Entries[14].StableId);   // after the classic teams, in manifest order
    }

    [SkippableFact]
    public void ErrorsOfTeamFiles()
    {
        string classic = Classic();
        var named = new JsonObject { ["id"] = "a", ["template"] = "classic/brazil", ["names"] = Names("А", "A") };
        Assert.Equal(PackError.UnknownTeam, Fails(() => ContentPack.LoadSet(classic, Mod("m1", ("a", new JsonObject { ["id"] = "a", ["template"] = "classic/nowhere", ["names"] = Names("А", "A") })))));
        Assert.Equal(PackError.DuplicateTeam, Fails(() => ContentPack.LoadSet(classic, Mod("m2", ("a", named), ("b", (JsonObject)named.DeepClone())))));
        var badSuper = (JsonObject)named.DeepClone();
        badSuper["characters"] = new JsonArray(Enumerable.Range(0, 6).Select(_ => (JsonNode)new JsonObject { ["super"] = new JsonObject { ["id"] = "0x2D" } }).ToArray());
        Assert.Equal(PackError.UnknownSuper, Fails(() => ContentPack.LoadSet(classic, Mod("m3", ("a", badSuper)))));
        Assert.Equal(PackError.ManifestInvalid, Fails(() => ContentPack.LoadSet(classic, Mod("m4", ("a", new JsonObject { ["id"] = "a", ["names"] = Names("А", "A") })))));
        var later = new JsonObject { ["id"] = "b", ["template"] = "m5/a", ["names"] = Names("Б", "B") };
        Assert.Equal(PackError.UnknownTeam, Fails(() => ContentPack.LoadSet(classic, Mod("m5", ("b", later), ("a", (JsonObject)named.DeepClone())))));
        ResolvedContent ok = ContentPack.LoadSet(classic, Mod("m6", ("a", (JsonObject)named.DeepClone()), ("b", new JsonObject { ["id"] = "b", ["template"] = "m6/a" })));
        Assert.Equal("A", ok.Teams.Find("m6/b")!.Names!["en"]);   // a mod template gives its names
        Assert.Equal(5, ok.Teams.Find("m6/b")!.ClassicIndex);
    }

    private static PackError Fails(Func<object> action) => Assert.Throws<PackValidationException>(action).Code;

    [SkippableFact]
    public void HiddenTeamsAreNotOfferedAndModTeamsEnterTheHash()
    {
        string classic = Classic();
        ResolvedContent plain = ContentPack.LoadSet(classic);
        var team = new JsonObject { ["id"] = "wolves", ["template"] = "classic/brazil", ["names"] = Names("Волки", "Wolves") };
        ResolvedContent a = ContentPack.LoadSet(classic, Mod("m", ("w", team)));
        team["characters"] = new JsonArray(Enumerable.Range(0, 6).Select(_ => (JsonNode)new JsonObject { ["hp"] = 99 }).ToArray());
        ResolvedContent b = ContentPack.LoadSet(classic, Mod("m2", ("w", team)));
        Assert.NotEqual(plain.GameplayHash, a.GameplayHash);
        Assert.NotEqual(a.GameplayHash, b.GameplayHash);
        Assert.Equal(15, a.Teams.Offered(null).Count);
        IReadOnlyList<TeamEntry> offered = a.Teams.Offered(new[] { "m/wolves", "classic/korea" });
        Assert.Equal(13, offered.Count);
        Assert.DoesNotContain(offered, e => e.StableId is "m/wolves" or "classic/korea");
        Assert.Equal(14, a.Teams.Offered(null, classicOnly: true).Count);
        Assert.Equal("Wolves", a.Teams.Find("m/wolves")!.Name(Kunio.Game.Content.Text.Strings.Create("en")));
    }

    /// <summary>A mod team plays a match: its record reaches the start, and the match against its own template runs (mirror).</summary>
    [SkippableFact]
    public void AModTeamPlaysAMatch()
    {
        var team = new JsonObject
        {
            ["id"] = "wolves", ["template"] = "classic/brazil", ["names"] = Names("Волки", "Wolves"),
            ["characters"] = new JsonArray(Enumerable.Range(0, 6).Select(_ => (JsonNode)new JsonObject { ["hp"] = 0x77 }).ToArray()),
        };
        ResolvedContent c = ContentPack.LoadSet(Classic(), Mod("m", ("w", team)));
        TeamEntry wolves = c.Teams.Find("m/wolves")!;
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 60, team0: wolves.ClassicIndex, team1: 5, allowSameTeam: true);
        TeamRecord[] records = c.Teams.MatchRecords("m/wolves", "classic/brazil");
        MatchStart start = MatchStarter.Start(config, c.Rom, 0x1357, records);
        for (int x = 0; x < 12; x += 2) Assert.Equal(0x77, start.Ram[0x4E4 + x]);
        for (int x = 1; x < 12; x += 2) Assert.NotEqual(0x77, start.Ram[0x4E4 + x]);
        ClassicMatch m = start.Match(c.Rom, new MatchRules(config, false));
        var pads = new byte[m.Humans != null ? 12 : 4];
        for (int s = 0; s < 200000 && !m.Over; s++) m.Step(pads);
        Assert.True(m.Over);
        Assert.Equal(0x77, wolves.Record.Roster(0, 0));   // the match played a copy
    }

    /// <summary>E7.k: the mods folder: the player's order first, then by name; a broken mod is skipped with its error.</summary>
    [SkippableFact]
    public void ModsFolderLoadsInOrderAndSkipsBrokenMods()
    {
        string classic = Classic();
        string mods = Path.Combine(_root, "mods");
        Directory.CreateDirectory(mods);
        foreach (string id in new[] { "a-mod", "b-mod" })
            Directory.Move(Mod(id, ("t", new JsonObject { ["id"] = "t", ["template"] = "classic/italy", ["names"] = Names("Т", "T") })), Path.Combine(mods, id));
        Directory.CreateDirectory(Path.Combine(mods, "broken"));
        File.WriteAllText(Path.Combine(mods, "broken", "manifest.json"), "{");
        Directory.CreateDirectory(Path.Combine(mods, "no-manifest"));

        ResolvedContent c = ModSet.Load(classic, mods, new[] { "b-mod", "missing" }, out IReadOnlyList<string> errors);
        Assert.Equal(new[] { "b-mod/t", "a-mod/t" }, c.Teams.ModTeams.Select(t => t.StableId));
        Assert.Single(errors);
        Assert.StartsWith("broken:", errors[0]);
        Assert.Empty(ModSet.Folders(Path.Combine(_root, "nowhere"), null));
        ResolvedContent none = ModSet.Load(classic, null, null, out errors);
        Assert.Equal(ContentPack.LoadSet(classic).GameplayHash, none.GameplayHash);
        Assert.Empty(errors);
    }

    /// <summary>E7.k: the editor's sheet of a classic team and of a mod team.</summary>
    [SkippableFact]
    public void TeamSheetShowsTheRecord()
    {
        string classic = Classic();
        var team = new JsonObject
        {
            ["id"] = "w", ["template"] = "classic/japan-2", ["names"] = Names("Волки", "Wolves"),
            ["characters"] = new JsonArray(Enumerable.Range(0, 6).Select(i => (JsonNode)new JsonObject
                { ["names"] = Names($"В{i}", $"W{i}"), ["contact"] = 3, ["speedClass"] = 2 }).ToArray()),
        };
        ResolvedContent c = ContentPack.LoadSet(classic, Mod("m", ("w", team)));
        var en = Kunio.Game.Content.Text.Strings.Create("en", c.Text);
        TeamSheet brazil = TeamSheet.Of(c.Teams.Find("classic/brazil")!, en);
        Assert.Equal("BRAZIL", brazil.Name);
        Assert.Equal(6, brazil.Characters.Count);
        TeamRecord r = brazil.Entry.Record;
        Assert.Equal(r.Roster(2, 0), brazil.Characters[2].Hp);
        Assert.Equal(TeamSheet.ContactStrengths[r.Roster(2, 2) & 3], brazil.Characters[2].ContactStrength);
        Assert.Equal(r.SuperId(2), brazil.Characters[2].SuperId);
        Assert.Contains(brazil.Fields, f => f.Key == "editor.field.id" && f.Value == "classic/brazil");

        TeamSheet wolves = TeamSheet.Of(c.Teams.Find("m/w")!, en);
        Assert.Equal("Wolves", wolves.Name);
        Assert.Equal(new[] { 7, 8, 9, 10, 11, 12 }, wolves.Characters.Select(ch => ch.Number));   // Japan 2's numbers
        Assert.All(wolves.Characters, ch => Assert.Equal(8, ch.ContactStrength));
        Assert.All(wolves.Characters, ch => Assert.Equal('C', ch.SpeedLetter));
        Assert.Equal("W3", wolves.Characters[3].Name);
        Assert.Contains(wolves.Fields, f => f.Key == "editor.field.look" && f.Value == "JAPAN 2");
    }

    /// <summary>E7.q: every super a team file may name has a descriptive name in both languages.</summary>
    [Fact]
    public void EverySuperHasAName()
    {
        foreach (string language in new[] { "en", "ru" })
        {
            var strings = JsonNode.Parse(File.ReadAllText(Path.Combine(LocalAssets.RepositoryRoot, "data", "text", language + ".json")))!["strings"]!.AsObject();
            for (int s = 0; s <= 0x30; s++)
            {
                string key = TeamSheet.SuperKey(s);
                Assert.Equal(TeamFile.IsSuper(s), strings.ContainsKey(key));
                if (TeamFile.IsSuper(s)) Assert.False(string.IsNullOrWhiteSpace((string?)strings[key]), key);
            }
        }
    }

    /// <summary>E7.l: the editor's draft of every classic team, saved into a mod by <see cref="ModWriter"/>, loads as the same record
    /// and names; a mod team is edited and saved back, then deleted, and the emptied mod goes away.</summary>
    [SkippableFact]
    public void EditorDraftsSaveEditAndDelete()
    {
        string classic = Classic();
        string mods = Path.Combine(_root, "mods");
        ResolvedContent c = ContentPack.LoadSet(classic);
        var text = Kunio.Game.Content.Text.Strings.Create("ru", c.Text);
        for (int t = 0; t < 14; t++)
        {
            TeamDraft d = TeamDraft.NewFrom(c.Teams.Entries[t], text, "classic", $"copy-{t}", $"Копия {t}", $"Copy {t}");
            ModWriter.SaveTeam(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", d, isNew: true);
        }
        ResolvedContent saved = ModSet.Load(classic, mods, null, out IReadOnlyList<string> errors);
        Assert.Empty(errors);
        for (int t = 0; t < 14; t++)
        {
            TeamEntry copy = saved.Teams.Find($"my-teams/copy-{t}")!;
            Assert.Equal(saved.Teams.Entries[t].Record.Canonical(), copy.Record.Canonical());
            Assert.Equal(t, copy.ClassicIndex);
            Assert.Equal($"Copy {t}", copy.Names!["en"]);
            Assert.Equal(TeamSheet.Of(saved.Teams.Entries[t], text).Characters[3].Name, copy.PlayerNames[3]!["ru"]);
        }

        TeamDraft wolves = TeamDraft.NewFrom(saved.Teams.Find("classic/brazil")!, text, "classic", "copy-5", "В", "W");
        Assert.Equal(PackError.DuplicateTeam, Fails(() => ModWriter.SaveTeam(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", wolves, isNew: true)));
        TeamDraft edit = TeamDraft.Of(saved.Teams.Find("my-teams/copy-5")!, text, "classic");
        edit.Characters[0].Hp = 0x77; edit.Characters[0].SuperId = 0x0D; edit.Weather = 3; edit.NameRu = "Волки";
        ModWriter.SaveTeam(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", edit, isNew: false);
        edit.Characters[1].SuperId = 0x2D;                                                    // not a super: refused, nothing written
        Assert.Equal(PackError.UnknownSuper, Fails(() => edit.ToJson()));
        ResolvedContent edited = ModSet.Load(classic, mods, null, out errors);
        Assert.Empty(errors);
        TeamEntry w = edited.Teams.Find("my-teams/copy-5")!;
        int row = Kunio.Game.Core.Flow.Teams.FirstCharacter(w.ClassicIndex);
        Assert.Equal(0x77, w.Record.Roster(row, 0));
        Assert.Equal(0x0D, w.Record.SuperId(row));
        Assert.Equal(3, w.Record.WeatherRow);
        Assert.Equal("Волки", w.Names!["ru"]);
        Assert.NotEqual(saved.GameplayHash, edited.GameplayHash);
        string manifest = File.ReadAllText(Path.Combine(mods, "my-teams", "manifest.json"));
        Assert.Contains("\"version\": \"1.0.14\"", manifest);                               // 13 saves into the mod after its creation, then the edit

        for (int t = 0; t < 14; t++) Assert.Equal(t == 13, ModWriter.DeleteTeam(mods, ModWriter.EditorPackId, $"copy-{t}"));
        Assert.False(Directory.Exists(Path.Combine(mods, "my-teams")));
        Assert.Equal(c.GameplayHash, ModSet.Load(classic, mods, null, out _).GameplayHash);
    }
}
