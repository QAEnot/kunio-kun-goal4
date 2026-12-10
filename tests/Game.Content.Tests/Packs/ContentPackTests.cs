using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;

namespace Kunio.Game.Content.Tests.Packs;

/// <summary>E7.b: the loader against synthetic packs (no ROM bytes; docs/CONTENT_PACKS.md).</summary>
public sealed class ContentPackTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kunio-packs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // ---- builders ----------------------------------------------------------------------------------------------

    private sealed class PackBuilder(string dir, string id, string kind)
    {
        public readonly JsonObject Manifest = new()
        {
            ["format"] = 1, ["id"] = id, ["name"] = id, ["version"] = "1.0.0", ["kind"] = kind, ["files"] = new JsonArray(),
        };

        public PackBuilder File(string path, string fileKind, byte[] bytes, Action<JsonObject>? extra = null)
        {
            string full = Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            System.IO.File.WriteAllBytes(full, bytes);
            var entry = new JsonObject { ["path"] = path, ["kind"] = fileKind, ["sha256"] = Sha(bytes), ["size"] = bytes.Length };
            extra?.Invoke(entry);
            ((JsonArray)Manifest["files"]!).Add(entry);
            return this;
        }

        public string Write()
        {
            Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(Path.Combine(dir, "manifest.json"), Manifest.ToJsonString());
            return dir;
        }
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>A base pack with PRG ranges 0x1C000+4 and 0x1C010+2 (values 1..6), a CHR of 0x5A and a palette.</summary>
    private PackBuilder Base(string id = "classic", (int Start, byte[] Bytes)[]? ranges = null, Action<JsonObject>? index = null)
    {
        ranges ??= new[] { (0x1C000, new byte[] { 1, 2, 3, 4 }), (0x1C010, new byte[] { 5, 6 }) };
        var list = new JsonArray();
        var blob = new List<byte>();
        foreach ((int start, byte[] bytes) in ranges)
        {
            list.Add(new JsonObject { ["start"] = $"0x{start:X5}", ["length"] = bytes.Length, ["offset"] = blob.Count });
            blob.AddRange(bytes);
        }
        var indexJson = new JsonObject { ["ranges"] = list };
        index?.Invoke(indexJson);
        var b = new PackBuilder(Path.Combine(_root, id), id, "base");
        b.Manifest["provides"] = new JsonObject { ["core"] = "classic-1" };
        b.File("rom/prg.index.json", "prg-index", Encoding.UTF8.GetBytes(indexJson.ToJsonString()));
        b.File("rom/prg.bin", "prg-ranges", blob.ToArray(), e => e["index"] = "rom/prg.index.json");
        b.File("rom/chr.bin", "chr", Enumerable.Repeat((byte)0x5A, ClassicPrgRom.ChrSize).ToArray());
        b.File("palette/nes.pal", "system-palette", new byte[192]);
        return b;
    }

    private PackBuilder Mod(string id, string requires = "classic", string range = ">=1.0.0 <2.0.0")
    {
        var b = new PackBuilder(Path.Combine(_root, id), id, "mod");
        b.Manifest["requires"] = new JsonArray(new JsonObject { ["id"] = requires, ["version"] = range });
        return b;
    }

    private static byte[] Patch(params (string Target, int Start, string Bytes)[] patches) =>
        Encoding.UTF8.GetBytes(new JsonObject
        {
            ["patches"] = new JsonArray(patches.Select(p => (JsonNode)new JsonObject { ["target"] = p.Target, ["start"] = $"0x{p.Start:X5}", ["bytes"] = p.Bytes }).ToArray()),
        }.ToJsonString());

    private static PackValidationException Fails(Func<object> action, PackError code)
    {
        var e = Assert.Throws<PackValidationException>(action);
        Assert.True(e.Code == code, $"expected {code}, got {e.Code}: {e.Message}");
        Assert.False(string.IsNullOrWhiteSpace(e.Detail));
        return e;
    }

    // ---- valid packs -------------------------------------------------------------------------------------------

    [Fact]
    public void BasePackLoadsIntoASparseRom()
    {
        ResolvedContent content = ContentPack.LoadSet(Base().Write());
        ClassicPrgRom rom = content.Rom;
        Assert.True(rom.IsSparse);
        Assert.Equal(0x0201, rom.ReadWord(ClassicRomAddress.Source(7, 0xC000)));
        Assert.Equal(6, rom.ReadByte(ClassicRomAddress.Source(7, 0xC011)));
        Assert.Equal(0x1C004, Assert.Throws<ClassicDataMissingException>(() => rom.ReadByte(ClassicRomAddress.Source(7, 0xC004))).Offset);
        Assert.Equal(0x5A, rom.ReadChr(3, 7));
        Assert.Equal(192, content.SystemPalette!.Length);
        Assert.Equal("classic@1.0.0", content.PackList);
        Assert.Empty(content.Warnings);
        Assert.Matches("^[0-9a-f]{64}$", content.GameplayHash);
        Assert.NotEqual(content.GameplayHash, content.PresentationHash);
    }

    private static byte[] Text(string language, string strings) =>
        Encoding.UTF8.GetBytes($"{{\"language\":\"{language}\",\"name\":\"{language}\",\"strings\":{{{strings}}}}}");

    [Fact]
    public void TextFilesOfModsReachTheSetInLoadOrder()
    {
        string basePath = Base().Write();
        string plain = ContentPack.LoadSet(basePath).PresentationHash;
        string a = Mod("text-a").File("text/ru.json", "text", Text("ru", "\"options.title\":\"A\"")).Write();
        string b = Mod("text-b").File("text/ru.json", "text", Text("ru", "\"options.title\":\"B\"")).File("text/de.json", "text", Text("de", "\"x\":\"y\"")).Write();
        ResolvedContent set = ContentPack.LoadSet(basePath, a, b);
        Assert.Equal(new[] { "ru", "ru", "de" }, set.Text.Select(t => t.Language));
        Assert.Equal("B", Kunio.Game.Content.Text.Strings.Create("ru", set.Text)["options.title"]);
        Assert.Equal(set.GameplayHash, ContentPack.LoadSet(basePath).GameplayHash);   // text is presentation only
        Assert.NotEqual(plain, set.PresentationHash);
        Assert.Equal(plain, ContentPack.PresentationHash(ContentPack.LoadSet(basePath).SystemPalette, ContentPack.LoadSet(basePath).PresentationChr,
            ContentPack.LoadSet(basePath).DmcSamples));
    }

    [Fact]
    public void KitFilesOfModsReachTheSetInLoadOrder()
    {
        string basePath = Base().Write();
        string plain = ContentPack.LoadSet(basePath).PresentationHash;
        byte[] kitsA = Encoding.UTF8.GetBytes("{\"kits\":[{\"team\":3,\"colours\":{\"shirt\":\"#102030\"}}]}");
        byte[] kitsB = Encoding.UTF8.GetBytes("{\"kits\":[{\"team\":3,\"colours\":{\"shirt\":\"nes:16\"}},{\"team\":3,\"keeper\":true,\"colours\":{}}]}");
        string a = Mod("kits-a").File("kits/a.json", "kits", kitsA).Write();
        string b = Mod("kits-b").File("kits/b.json", "kits", kitsB).Write();
        ResolvedContent set = ContentPack.LoadSet(basePath, a, b);
        Assert.Equal(new[] { (3, false), (3, false), (3, true) }, set.Kits.Select(k => (k.Team, k.Keeper)));
        Assert.Equal(Kunio.Game.Content.Kits.KitValue.Rgb(0x10, 0x20, 0x30), set.Kits[0].Colours["shirt"]);
        Assert.Equal(Kunio.Game.Content.Kits.KitValue.Nes(0x16), set.Kits[1].Colours["shirt"]);
        Assert.Equal(set.GameplayHash, ContentPack.LoadSet(basePath).GameplayHash);   // kits are presentation only
        Assert.NotEqual(plain, set.PresentationHash);
        Assert.NotEqual(ContentPack.LoadSet(basePath, a).PresentationHash, set.PresentationHash);
        Assert.Empty(ContentPack.LoadSet(basePath).Kits);

        string bad = Mod("bad-kits").File("kits/x.json", "kits", Encoding.UTF8.GetBytes("{\"kits\":[{\"team\":14,\"colours\":{}}]}")).Write();
        Fails(() => ContentPack.Load(bad), PackError.InvalidValue);
    }

    [Fact]
    public void NamedKitsMergeByNameAndListPerTeam()
    {
        // E20.b: entries merge by (team, keeper, name) role by role in load order; Kits keeps only the default kits (the client's
        // pack kits of E16.a); KitNames lists the default first, then names by first appearance; a missing keeper kit is the default one.
        string basePath = Base().Write();
        byte[] kitsA = Encoding.UTF8.GetBytes("{\"kits\":[{\"team\":3,\"colours\":{\"shirt\":\"#102030\"}}," +
            "{\"team\":3,\"name\":\"away\",\"colours\":{\"shirt\":\"#FFFFFF\",\"shorts\":\"nes:0F\"}}," +
            "{\"team\":3,\"keeper\":true,\"colours\":{\"shirt\":\"nes:2A\"}}]}");
        byte[] kitsB = Encoding.UTF8.GetBytes("{\"kits\":[{\"team\":3,\"name\":\"retro\",\"colours\":{}}," +
            "{\"team\":3,\"name\":\"away\",\"colours\":{\"shirt\":\"nes:30\"}},{\"team\":4,\"name\":\"away\",\"colours\":{}}]}");
        string a = Mod("kits-a").File("kits/a.json", "kits", kitsA).Write();
        string b = Mod("kits-b").File("kits/b.json", "kits", kitsB).Write();
        ResolvedContent set = ContentPack.LoadSet(basePath, a, b);
        Assert.Equal(6, set.AllKits.Count);
        Assert.Equal(new[] { (3, false), (3, true) }, set.Kits.Select(k => (k.Team, k.Keeper)));
        Assert.Equal(new[] { "", "away", "retro" }, set.KitNames(3));
        Assert.Equal(new[] { "", "away" }, set.KitNames(4));
        Assert.Equal(new[] { "" }, set.KitNames(0));
        var away = set.KitOf(3, false, "away");
        Assert.Equal(Kunio.Game.Content.Kits.KitValue.Nes(0x30), away["shirt"]);           // b's role replaces a's
        Assert.Equal(Kunio.Game.Content.Kits.KitValue.Nes(0x0F), away["shorts"]);          // a's other role stays
        Assert.Equal(Kunio.Game.Content.Kits.KitValue.Rgb(0x10, 0x20, 0x30), set.KitOf(3, false, "")["shirt"]);
        Assert.Equal(Kunio.Game.Content.Kits.KitValue.Nes(0x2A), set.KitOf(3, true, "away")["shirt"]);   // no "away" keeper: the default one
        Assert.Empty(set.KitOf(3, false, "retro"));
        Assert.Empty(set.KitOf(9, false, ""));
    }

    [Fact]
    public void SpriteSheetsReachTheSetAndNeedAChrTile()
    {
        string basePath = Base().Write();
        string plain = ContentPack.LoadSet(basePath).PresentationHash;
        byte[] png = IndexedPng.Encode(16, 8, Enumerable.Range(0, 128).Select(i => (byte)(i % 16)).ToArray(), new byte[48], 4);
        string a = Mod("art").File("graphics/a.png", "sprite-sheet", png, e => e["chrTile"] = 0x100).Write();
        ResolvedContent set = ContentPack.LoadSet(basePath, a);
        Assert.Equal((0x100, 2), (set.SpriteSheets.Single().FirstTile, set.SpriteSheets.Single().TileCount));
        Assert.Equal(set.GameplayHash, ContentPack.LoadSet(basePath).GameplayHash);   // art is presentation only
        Assert.NotEqual(plain, set.PresentationHash);
        string moved = Mod("art-moved").File("graphics/a.png", "sprite-sheet", png, e => e["chrTile"] = 0x101).Write();
        Assert.NotEqual(set.PresentationHash, ContentPack.LoadSet(basePath, moved).PresentationHash);

        Fails(() => ContentPack.Load(Mod("no-tile").File("graphics/a.png", "sprite-sheet", png).Write()), PackError.ManifestInvalid);
        Fails(() => ContentPack.Load(Mod("bad-tile").File("graphics/a.png", "sprite-sheet", png, e => e["chrTile"] = "1").Write()), PackError.ManifestInvalid);
        Fails(() => ContentPack.Load(Mod("bad-png").File("graphics/a.png", "sprite-sheet", new byte[] { 1, 2 }, e => e["chrTile"] = 0).Write()), PackError.InvalidValue);
    }

    [Fact]
    public void InvalidTextFilesAreRejectedAtLoad()
    {
        string bad = Mod("bad-text").File("text/ru.json", "text", Text("en", "")).Write();
        Fails(() => ContentPack.Load(bad), PackError.InvalidValue);
        string twice = Mod("twice").File("text/ru.json", "text", Text("ru", "")).File("lang/ru.json", "text", Text("ru", "")).Write();
        Fails(() => ContentPack.Load(twice), PackError.ManifestInvalid);
    }

    [Fact]
    public void ZipFormAndSplitRangesGiveTheSameHashes()
    {
        string folder = Base().Write();
        string zip = Path.Combine(_root, "classic.kpack");
        ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.Optimal, includeBaseDirectory: false);
        ResolvedContent a = ContentPack.LoadSet(folder), b = ContentPack.LoadSet(zip);
        Assert.Equal(a.GameplayHash, b.GameplayHash);
        Assert.Equal(a.PresentationHash, b.PresentationHash);

        // The same bytes split into more ranges: the hash covers maximal runs, so it does not change.
        ResolvedContent c = ContentPack.LoadSet(Base("classic-split", new[]
        {
            (0x1C000, new byte[] { 1, 2 }), (0x1C002, new byte[] { 3, 4 }), (0x1C010, new byte[] { 5, 6 }),
        }).Write());
        Assert.Equal(a.GameplayHash, c.GameplayHash);
    }

    [Fact]
    public void ModsApplyInOrderAndReportConflicts()
    {
        string basePath = Base().Write();
        string a = Mod("mod-a").File("patches/a.patch.json", "patch", Patch(("prg", 0x1C001, "AA BB"), ("chr", 0x00010, "11"))).Write();
        string b = Mod("mod-b", "mod-a", ">=1.0.0").File("patches/b.patch.json", "patch", Patch(("prg", 0x1C002, "CC"))).Write();
        ResolvedContent plain = ContentPack.LoadSet(basePath);
        ResolvedContent modded = ContentPack.LoadSet(basePath, a, b);
        var rom = modded.Rom;
        Assert.Equal(new byte[] { 1, 0xAA, 0xCC, 4 }, rom.Slice(ClassicRomAddress.Source(7, 0xC000), 4).ToArray());
        Assert.Equal(0x11, rom.ReadChr(0, 0x10));
        Assert.Equal("classic@1.0.0, mod-a@1.0.0, mod-b@1.0.0", modded.PackList);
        PackWarning w = Assert.Single(modded.Warnings);
        Assert.Equal("OverrideConflict", w.Code);
        Assert.Contains("1 byte(s) written by 'mod-a' are overwritten by 'mod-b'", w.Message);
        Assert.NotEqual(plain.GameplayHash, modded.GameplayHash);

        // A mod that changes only the palette keeps the gameplay hash.
        string pal = Mod("palette-only").File("palette/nes.pal", "system-palette", Enumerable.Repeat((byte)7, 192).ToArray()).Write();
        ResolvedContent recoloured = ContentPack.LoadSet(basePath, pal);
        Assert.Equal(plain.GameplayHash, recoloured.GameplayHash);
        Assert.NotEqual(plain.PresentationHash, recoloured.PresentationHash);
        Assert.Equal(7, recoloured.SystemPalette![0]);
    }

    // ---- errors --------------------------------------------------------------------------------------------------

    [Fact]
    public void WrongHashMissingFileAndWrongSizeAreRejected()
    {
        string dir = Base().Write();
        File.WriteAllBytes(Path.Combine(dir, "palette", "nes.pal"), Enumerable.Repeat((byte)1, 192).ToArray());
        Assert.Contains("palette/nes.pal", Fails(() => ContentPack.Load(dir), PackError.HashMismatch).Message);

        dir = Base("classic-2").Write();
        File.Delete(Path.Combine(dir, "rom", "chr.bin"));
        Fails(() => ContentPack.Load(dir), PackError.FileMissing);

        dir = Base("classic-3").Write();
        File.WriteAllBytes(Path.Combine(dir, "palette", "nes.pal"), new byte[191]);
        Fails(() => ContentPack.Load(dir), PackError.SizeMismatch);

        Fails(() => ContentPack.Load(Path.Combine(_root, "nothing-here")), PackError.ManifestMissing);
    }

    [Fact]
    public void ManifestRulesAreEnforced()
    {
        var b = Base();
        b.Manifest["format"] = 2;
        Fails(() => ContentPack.Load(b.Write()), PackError.UnsupportedFormat);

        b = Base("classic-b");
        b.Manifest["colour"] = "red";
        Assert.Contains("/colour", Fails(() => ContentPack.Load(b.Write()), PackError.UnknownField).Message);

        b = Base("classic-c");
        ((JsonObject)((JsonArray)b.Manifest["files"]!)[0]!)["path"] = "../escape.json";
        Fails(() => ContentPack.Load(b.Write()), PackError.InvalidPath);

        b = Base("classic-d");
        b.Manifest["version"] = "1.0";
        Fails(() => ContentPack.Load(b.Write()), PackError.ManifestInvalid);

        b = Base("classic-e");
        b.Manifest["source"] = new JsonObject { ["romSha256"] = new string('0', 64) };
        Fails(() => ContentPack.Load(b.Write()), PackError.RomMismatch);

        string mod = Mod("shot-mod").File("shots/x.shot.json", "shot", Encoding.UTF8.GetBytes("{\"slot\":0}")).Write();
        Fails(() => ContentPack.Load(mod), PackError.KindNotSupported);
        mod = Mod("team-mod").File("teams/x.team.json", "team", Encoding.UTF8.GetBytes("{\"slot\":0}")).Write();
        Fails(() => ContentPack.Load(mod), PackError.UnknownField);   // E7.j: team files are read
    }

    [Fact]
    public void BadRangesAreRejected()
    {
        Fails(() => ContentPack.Load(Base("overlap", new[] { (0x100, new byte[4]), (0x102, new byte[4]) }).Write()), PackError.RangeInvalid);
        Fails(() => ContentPack.Load(Base("unsorted", new[] { (0x200, new byte[1]), (0x100, new byte[1]) }).Write()), PackError.RangeInvalid);
        Fails(() => ContentPack.Load(Base("past-end", new[] { (0x1FFFF, new byte[2]) }).Write()), PackError.RangeInvalid);
        Fails(() => ContentPack.Load(Base("gap", index: j => ((JsonObject)((JsonArray)j["ranges"]!)[1]!)["offset"] = 5).Write()), PackError.RangeInvalid);
    }

    [Fact]
    public void LoadOrderRulesAreEnforced()
    {
        ContentPack basePack = ContentPack.Load(Base().Write());
        ContentPack needsOther = ContentPack.Load(Mod("needs-other", "other-base").Write());
        Assert.Contains("other-base", Fails(() => ContentPack.Resolve(basePack, new[] { needsOther }), PackError.MissingRequirement).Message);

        ContentPack tooNew = ContentPack.Load(Mod("too-new", "classic", ">=2.0.0").Write());
        Fails(() => ContentPack.Resolve(basePack, new[] { tooNew }), PackError.MissingRequirement);

        ContentPack a = ContentPack.Load(Mod("mod-a").Write());
        ContentPack b = ContentPack.Load(Mod("mod-b", "mod-a").Write());
        Fails(() => ContentPack.Resolve(basePack, new[] { b, a }), PackError.MissingRequirement);   // order matters
        Fails(() => ContentPack.Resolve(basePack, new[] { a, a }), PackError.DuplicateId);
        Fails(() => ContentPack.Resolve(a, Array.Empty<ContentPack>()), PackError.BaseMissing);
        Fails(() => ContentPack.Resolve(basePack, new[] { ContentPack.Load(Base("second-base").Write()) }), PackError.SeveralBases);

        ContentPack outside = ContentPack.Load(Mod("outside").File("p.patch.json", "patch", Patch(("prg", 0x1C004, "01"))).Write());
        Assert.Contains("0x1C004", Fails(() => ContentPack.Resolve(basePack, new[] { outside }), PackError.PatchOutsideBase).Message);
    }

    [Fact]
    public void ZipRulesAreEnforced()
    {
        string zip = Path.Combine(_root, "bad.kpack");
        Directory.CreateDirectory(_root);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("../evil.txt");
        }
        Fails(() => ContentPack.Load(zip), PackError.InvalidPath);

        File.WriteAllBytes(zip, new byte[] { 1, 2, 3 });
        Fails(() => ContentPack.Load(zip), PackError.ManifestInvalid);
    }

    // E8.e: DMC samples are a base-pack file outside the gameplay hash; the presentation hash covers them.
    [Fact]
    public void DmcSamplesStayOutOfTheGameplayHash()
    {
        ResolvedContent plain = ContentPack.LoadSet(Base("plain").Write());
        byte[] sample = { 0xAA, 0x55, 0x0F };
        var index = new JsonObject { ["ranges"] = new JsonArray(new JsonObject { ["start"] = "0x1FE40", ["length"] = 3, ["offset"] = 0 }) };
        string dir = Base("with-dmc")
            .File("audio/dmc.index.json", "dmc-index", Encoding.UTF8.GetBytes(index.ToJsonString()))
            .File("audio/dmc.bin", "dmc-samples", sample, e => e["index"] = "audio/dmc.index.json")
            .Write();
        ResolvedContent withDmc = ContentPack.LoadSet(dir);

        Assert.Equal(plain.GameplayHash, withDmc.GameplayHash);
        Assert.NotEqual(plain.PresentationHash, withDmc.PresentationHash);
        Assert.True(withDmc.TryReadSample(0x1FE41, out byte b) && b == 0x55);
        Assert.False(withDmc.TryReadSample(0x1FE43, out _));
        Assert.False(plain.TryReadSample(0x1FE40, out _));
        Assert.Throws<ClassicDataMissingException>(() => withDmc.Rom.ReadByte(ClassicRomAddress.Physical(15, 0xFE40)));  // not readable by Core

        string modDir = Mod("dmc-mod")
            .File("audio/dmc.index.json", "dmc-index", Encoding.UTF8.GetBytes(index.ToJsonString()))
            .File("audio/dmc.bin", "dmc-samples", sample, e => e["index"] = "audio/dmc.index.json")
            .Write();
        Fails(() => ContentPack.Load(modDir), PackError.ManifestInvalid);

        string noIndex = Base("dmc-no-index").File("audio/dmc.bin", "dmc-samples", sample, e => e["index"] = "audio/missing.json").Write();
        Fails(() => ContentPack.Load(noIndex), PackError.FileMissing);
    }
}
