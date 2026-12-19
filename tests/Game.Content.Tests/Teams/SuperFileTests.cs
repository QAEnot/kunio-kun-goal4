using System.Text;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests.TeamFiles;

/// <summary>E27.g: custom super files, their art, refs from teams, hashes and the editor's writes (docs/CONTENT_PACKS.md §3.6).</summary>
public sealed class SuperFileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kunio-supers-" + Guid.NewGuid().ToString("N"));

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

    private static CustomSuper Comet(string key = "my-teams/comet")
    {
        var s = new CustomSuper(key) { StartSound = 0x2A };
        var a = new SuperPhase { Speed = 8, Lift = 2, AimY = -128, Frames = 20, Next = 1, Sound = 0x29 };
        a.Steps.Add(new SuperStep(4, 0)); a.Steps.Add(new SuperStep(4, 1, 0x3E));
        var b = new SuperPhase { Speed = 0, End = PhaseEnd.Distance, Next = 2, After = FramesEnd.Hold, Strength = 1 };
        b.Steps.Add(new SuperStep(2, 1));
        var c = new SuperPhase { Speed = 16, Lift = 4, Gravity = 96, End = PhaseEnd.Landing, SpeedLimit = false, WaitTouchdown = true, After = FramesEnd.Next };
        c.Steps.Add(new SuperStep(2, 0));
        s.Phases.AddRange(new[] { a, b, c });
        return s;
    }

    private static readonly SuperArtLayout Layout = new(10, 12, 5, 6, 2);

    // Two looks: a dot of colour 1 at the anchor in look 0, colour 200 (beyond the NES palette) one pixel right in look 1; labels 253.
    private static byte[] Art()
    {
        int w = Layout.Width, h = Layout.Height;
        var px = new byte[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (x % 10 == 0 || y % 12 == 0) px[y * w + x] = 254;
        px[6 * w + 5] = 1;
        px[6 * w + 10 + 6] = 200;
        px[10 * w + 3] = 253;
        var pal = new byte[256 * 3];
        pal[3] = 10; pal[4] = 20; pal[5] = 30;
        pal[600] = 250; pal[601] = 128; pal[602] = 7;
        return IndexedPng.Encode(w, h, px, pal);
    }

    private static PackError Fails(Func<object> action) => Assert.Throws<PackValidationException>(action).Code;

    [SkippableFact]
    public void CustomSkillSurvivesEditorSaveAndHasSeparateArtworkAndGameplayHashes()
    {
        string classic = Classic(), mods = Path.Combine(_root, "mods");
        var plain = ContentPack.LoadSet(classic);
        var text = Strings.Create("ru", plain.Text);
        var team = TeamDraft.NewFrom(plain.Teams.Find("classic/brazil")!, text, "classic", "wolves", "Волки", "Wolves");
        var pixels = new byte[SkillPhase.Width * SkillPhase.Height];
        pixels[42] = 9;
        var dash = new SkillDraft { Name = "Рывок", Characters = 5, Phases =
            [new() { Pose = 15 }, new() { Steps = 3, Direction = 8, Pixels = pixels }, new() { Steps = 2 }] };
        team.CustomSkills.Add(dash);
        ResolvedContent Save(bool first = false)
        {
            ModWriter.SaveTeam(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", team, isNew: first);
            var result = ModSet.Load(classic, mods, null, out var errors);
            Assert.Empty(errors);
            return result;
        }
        var loaded = Save(true);
        var roster = loaded.Teams.MatchRecords("classic/italy", "my-teams/wolves");
        Assert.Empty(roster[0].CustomSkills);
        var move = Assert.Single(roster[1].CustomSkills);
        Assert.Equal(("Рывок", 5, 9), (move.Name, move.Characters, move.Duration));
        Assert.Equal(15, move.At(3)!.Pose);
        Assert.True(move.At(4)!.Pixels.SequenceEqual(pixels));
        Assert.Null(move.At(9));
        var draft = TeamDraft.Of(loaded.Teams.Find("my-teams/wolves")!, text, "classic");
        Assert.Equal(pixels, Assert.Single(draft.CustomSkills).Phases[1].Pixels);
        pixels[42] = 3;
        var repainted = Save();
        Assert.Equal(loaded.GameplayHash, repainted.GameplayHash);
        Assert.NotEqual(loaded.PresentationHash, repainted.PresentationHash);
        dash.Phases[0].Speed++;
        var faster = Save();
        Assert.NotEqual(repainted.GameplayHash, faster.GameplayHash);
        Assert.Equal(repainted.PresentationHash, faster.PresentationHash);
        dash.Phases[0].Jump = SkillJump.High;
        var jumping = Save();
        Assert.NotEqual(faster.GameplayHash, jumping.GameplayHash);
        var savedJump = TeamDraft.Of(jumping.Teams.Find("my-teams/wolves")!, text, "classic");
        Assert.Equal(SkillJump.High, savedJump.CustomSkills[0].Phases[0].Jump);
        dash.Phases[0].Jump = SkillJump.None;
        dash.InAir = true;
        var aerial = Save();
        Assert.NotEqual(faster.GameplayHash, aerial.GameplayHash);
        Assert.True(aerial.Teams.MatchRecords("my-teams/wolves", "classic/italy")[0].CustomSkills[0].InAir);
        dash.Phases[0].Jump = SkillJump.Normal;
        Assert.Throws<PackValidationException>(() => Save());
        dash.Phases[0].Jump = SkillJump.None;
        dash.Phases[0].Attack = SkillAttack.Strike;
        var attacking = Save();
        Assert.NotEqual(aerial.GameplayHash, attacking.GameplayHash);
        dash.AllowBots = true;
        dash.Phases[0].Reach = 26;
        dash.Phases[0].WidthY = 12;
        dash.Phases[0].Protected = true;
        dash.Phases[0].Sound = SkillSound.Swing;
        var guarded = Save();
        Assert.NotEqual(attacking.GameplayHash, guarded.GameplayHash);
        Assert.Equal(aerial.PresentationHash, guarded.PresentationHash);
        dash.Phases[0].Effect = SkillEffect.Spark;
        var spark = Save();
        Assert.NotEqual(guarded.PresentationHash, spark.PresentationHash);
        Assert.Equal(guarded.GameplayHash, spark.GameplayHash);
        var savedAttack = TeamDraft.Of(spark.Teams.Find("my-teams/wolves")!, text, "classic").CustomSkills.Single();
        Assert.True(savedAttack.AllowBots);
        Assert.True(savedAttack.Phases[0] is { Attack: SkillAttack.Strike, Reach: 26, WidthY: 12, Protected: true,
            Sound: SkillSound.Swing, Effect: SkillEffect.Spark });
        team.CustomSkills.Clear();
        Assert.Empty(Save().Teams.Find("my-teams/wolves")!.Record.CustomSkills);
    }

    [Theory]
    [InlineData("{\"steps\":0}")]
    [InlineData("{\"speed\":16}")]
    [InlineData("{\"jump\":3}")]
    [InlineData("{\"jump\":-1}")]
    [InlineData("{\"attack\":4}")]
    [InlineData("{\"attack\":1,\"reach\":32}")]
    [InlineData("{\"attack\":3,\"widthY\":-1}")]
    [InlineData("{\"reach\":7}")]
    [InlineData("{\"effect\":-1}")]
    [InlineData("{\"sound\":5}")]
    [InlineData("{\"direction\":3}")]
    [InlineData("{\"pixels\":\"AA==\"}")]
    [InlineData("{\"pixels\":\"bad\"}")]
    [InlineData("{\"unknown\":1}")]
    [InlineData("null")]
    public void CustomSkillRejectsInvalidPhaseInTeamFile(string phase)
    {
        string json = "{\"id\":\"a\",\"template\":\"classic/brazil\",\"customSkills\":[{\"name\":\"Dash\",\"phases\":[" + phase + "]}]}";
        Assert.Equal(PackError.InvalidValue, Fails(() => TeamFile.Parse(Encoding.UTF8.GetBytes(json), "p", "a.team.json")));
    }

    // E27.p: the editor writes // comments (its language) into super files; the loader skips them, and comments or trailing commas a
    // modder adds by hand. The commented file is the same super (canonical bytes, hence the gameplay hash).
    [Theory]
    [InlineData("ru", true)]
    [InlineData("en", true)]
    [InlineData("ru", false)]
    public void CommentedFileIsTheSameSuper(string language, bool art)
    {
        CustomSuper comet = Comet();
        comet.OwnArt = art;
        Strings notes = Strings.Create(language);
        byte[] json = art ? SuperFile.ToJson("comet", "Комета", "Comet", comet, "graphics/comet.super.png", Layout, "my-teams", notes)
            : SuperFile.ToJson("comet", "Комета", "Comet", comet, packId: "my-teams", notes: notes);
        string text = Encoding.UTF8.GetString(json);
        Assert.DoesNotContain("\"//\"", text);                                               // every marker became a comment
        Assert.Contains("// " + notes["superjson.f2.format"], text);
        Assert.Contains("// " + notes.Format("superjson.f2.phase", 2), text);
        Assert.Contains("// " + notes[art ? "superjson.f2.looks_art" : "superjson.f2.looks_rom"].Split('\n')[0], text);
        if (art) Assert.Contains("// " + notes.Format("superjson.f2.art.looks", 1).Split('\n')[0], text);
        SuperFile f = SuperFile.Parse(json, "my-teams", "supers/comet.super.json");
        Assert.Equal(comet.Canonical(), f.Super.Canonical());
        Assert.True(SuperFile.ToJson("comet", "Комета", "Comet", comet, art ? "graphics/comet.super.png" : null, art ? Layout : null, "my-teams")
            .Length < json.Length);
        string edited = System.Text.RegularExpressions.Regex.Replace(text.Replace("\"speed\": 16,", "\"speed\": 16, // faster\n /* block */"),
            "\"look\": 0(\r?\n)", "\"look\": 0,$1");                                          // a hand comment and trailing commas
        Assert.Contains("\"look\": 0,", edited);
        Assert.Contains("// faster", edited);
        Assert.Equal(comet.Canonical(), SuperFile.Parse(Encoding.UTF8.GetBytes(edited), "my-teams", "s").Super.Canonical());
    }

    [Fact]
    public void FileRoundTripsAndChecksEveryValue()
    {
        CustomSuper comet = Comet();
        comet.OwnArt = true;                                                                  // the file has art
        byte[] json = SuperFile.ToJson("comet", "Комета", "Comet", comet, "graphics/comet.super.png", Layout, "my-teams");
        SuperFile f = SuperFile.Parse(json, "my-teams", "supers/comet.super.json");
        Assert.Equal(comet.Canonical(), f.Super.Canonical());
        Assert.Equal("Комета", f.NameRu);
        Assert.Equal(2, f.ArtLayout!.Looks);
        Assert.True(f.Super.OwnArt);

        string ok = Encoding.UTF8.GetString(SuperFile.ToJson("x", "Х", "X", Comet("p/x"), packId: "p"));
        byte[] With(string from, string to) => Encoding.UTF8.GetBytes(ok.Replace(from, to));
        Assert.Equal(PackError.InvalidValue, Fails(() => SuperFile.Parse(With("\"speed\": 8", "\"speed\": 33"), "p", "s")));
        Assert.Equal(PackError.InvalidValue, Fails(() => SuperFile.Parse(With("\"next\": 1", "\"next\": 3"), "p", "s")));
        Assert.Equal(PackError.InvalidValue, Fails(() => SuperFile.Parse(With("\"duration\": 20", "\"duration\": \"forever\""), "p", "s")));
        Assert.Equal(PackError.InvalidValue, Fails(() => SuperFile.Parse(With("\"strength\": 1", "\"strength\": 3"), "p", "s")));
        Assert.Equal(PackError.InvalidValue, Fails(() => SuperFile.Parse(With("\"format\": 2", "\"format\": 1"), "p", "s")));
        Assert.Equal(PackError.UnknownField, Fails(() => SuperFile.Parse(With("\"speed\": 8", "\"speed\": 8, \"class\": 9"), "p", "s")));
        Assert.Equal(PackError.ManifestInvalid, Fails(() => SuperFile.Parse(With("\"duration\": 20,", ""), "p", "s")));
        var seven = Comet("p/z");
        for (int i = 0; i < 4; i++) seven.Phases.Add(seven.Phases[0].Clone());
        Assert.Equal(PackError.InvalidValue, Fails(() => SuperFile.ToJson("z", "Z", "Z", seven)));
    }

    [Fact]
    public void LooksPastTheArtAreRefused()
    {
        // Look 1 is used, the art has 1 look.
        Assert.Equal(PackError.InvalidValue, Fails(() => SuperFile.ToJson("y", "Y", "Y", Comet("p/y"), "graphics/y.png", new SuperArtLayout(10, 12, 5, 6, 1), "p")));
    }

    [Fact]
    public void ArtDecodesOwnColours()
    {
        SuperArt art = SuperArt.Decode(Art(), Layout);
        Assert.Equal(2, art.Looks.Count);
        SuperPixel a = Assert.Single(art.Looks[0]);
        Assert.True(a.X == 0 && a.Y == 0 && a.R == 10 && a.G == 20 && a.B == 30);
        SuperPixel b = Assert.Single(art.Looks[1]);
        Assert.True(b.X == 1 && b.Y == 0 && b.R == 250 && b.G == 128 && b.B == 7);
        Assert.Throws<FormatException>(() => SuperArt.Decode(Art(), new SuperArtLayout(10, 12, 5, 6, 3)));
    }

    /// <summary>A super saved by the editor's writer with its art, a team whose character names it: the mod loads, the record holds the
    /// super, a match gives it id $31, the hashes cover it; the super cannot be deleted while the team uses it.</summary>
    [SkippableFact]
    public void ModSuperLoadsAndPlays()
    {
        string classic = Classic();
        string mods = Path.Combine(_root, "mods");
        ResolvedContent plain = ContentPack.LoadSet(classic);
        var text = Kunio.Game.Content.Text.Strings.Create("ru", plain.Text);
        ModWriter.SaveSuper(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", "comet", "Комета", "Comet", Comet(), Art(), Layout);
        ResolvedContent onlySuper = ModSet.Load(classic, mods, null, out IReadOnlyList<string> errors);
        Assert.Empty(errors);
        Assert.NotEqual(plain.GameplayHash, onlySuper.GameplayHash);
        SuperEntry entry = Assert.Single(onlySuper.Teams.Supers);
        Assert.Equal("my-teams/comet", entry.StableId);
        Assert.Equal(2, entry.Art!.Looks.Count);

        TeamDraft wolves = TeamDraft.NewFrom(plain.Teams.Find("classic/brazil")!, text, "classic", "wolves", "Волки", "Wolves");
        wolves.Characters[0].SuperRef = "my-teams/comet"; wolves.Characters[0].SuperPower = 0x30;
        ModWriter.SaveTeam(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", wolves, isNew: true);
        ResolvedContent c = ModSet.Load(classic, mods, null, out errors);
        Assert.Empty(errors);
        TeamEntry team = c.Teams.Find("my-teams/wolves")!;
        int row = Kunio.Game.Core.Flow.Teams.FirstCharacter(team.ClassicIndex);
        Assert.Equal("my-teams/comet", team.Record.CustomSuper(row)!.Key);
        Assert.Equal(0x30, team.Record.SuperPower(row));
        Assert.Equal("my-teams/comet", TeamDraft.Of(team, text, "classic").Characters[0].SuperRef);

        TeamRecord[] records = c.Teams.MatchRecords("classic/italy", "my-teams/wolves");
        SuperTable table = SuperTable.ForTeams(records)!;
        Assert.Equal(0x31, table.IdOf("my-teams/comet"));
        var match = new ClassicStepState { Teams = records };
        Assert.True(match.CustomSupers!.IsCustom(0x33) && !match.CustomSupers.IsCustom(0x34));

        // The art is presentation: another PNG changes only the presentation hash.
        byte[] other = Art();
        var px = IndexedPng.Decode(other);
        px.Pixels[6 * Layout.Width + 5] = 2;
        ModWriter.SaveSuper(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", "comet", "Комета", "Comet", Comet(),
            IndexedPng.Encode(Layout.Width, Layout.Height, px.Pixels, px.Palette), Layout);
        ResolvedContent repainted = ModSet.Load(classic, mods, null, out errors);
        Assert.Empty(errors);
        Assert.Equal(c.GameplayHash, repainted.GameplayHash);
        Assert.NotEqual(c.PresentationHash, repainted.PresentationHash);

        // A ref to a super that is not loaded.
        string teamFile = Path.Combine(mods, "my-teams", "teams", "wolves.team.json");
        Assert.Equal(PackError.InvalidValue, Fails(() => ModWriter.DeleteSuper(mods, ModWriter.EditorPackId, "comet")));
        Assert.Contains("my-teams/comet", File.ReadAllText(teamFile));
        Assert.False(ModWriter.DeleteTeam(mods, ModWriter.EditorPackId, "wolves"));
        Assert.True(ModWriter.DeleteSuper(mods, ModWriter.EditorPackId, "comet"));
        Assert.False(Directory.Exists(Path.Combine(mods, "my-teams")));

        wolves.Characters[0].SuperRef = "my-teams/nowhere";
        ModWriter.SaveTeam(mods, ModWriter.EditorPackId, "My teams", "classic", "1.0.0", wolves, isNew: true);
        ModSet.Load(classic, mods, null, out errors);
        Assert.Contains(errors, e => e.Contains("UnknownSuper", StringComparison.Ordinal));
    }
}
