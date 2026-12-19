using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Kits;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;

using Kunio.Game.Content.TeamFiles;

namespace Kunio.Game.Content.Packs
{
    /// <summary>One PRG range of a base pack: PRG offset and its bytes.</summary>
    public sealed record PrgRange(int Start, byte[] Bytes);

    /// <summary>One byte write of a mod (a raw patch entry, docs/CONTENT_PACKS.md §3.4).</summary>
    public sealed record PackPatch(bool Chr, int Start, byte[] Bytes, string File);

    /// <summary>
    /// One loaded and verified content pack (docs/CONTENT_PACKS.md, format 1): every listed file is present with its
    /// size and SHA-256, and the kind-specific content is parsed. <see cref="Resolve"/> combines a base pack and mods.
    /// </summary>
    public sealed class ContentPack
    {
        public const int ChrBytes = ClassicPrgRom.ChrSize;
        public const int PaletteBytes = 192;
        public const int MaxJsonBytes = 4 * 1024 * 1024;

        private ContentPack(PackManifest manifest, string location, IReadOnlyList<PrgRange> prg, byte[]? chr, byte[]? palette, IReadOnlyList<PackPatch> patches,
            IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text)
        {
            Manifest = manifest; Location = location; PrgRanges = prg; Chr = chr; SystemPalette = palette; Patches = patches; DmcSamples = dmc;
            TextFiles = text;
        }

        /// <summary>Font files (§3.11, E15.b) in manifest order, with their bytes (presentation hash).</summary>
        /// <summary>E14.h.5: the pack's sound image file (§3.12), or null.</summary>
        public byte[]? SoundImageFile { get; private set; }

        /// <summary>E16.c: the pack's sprite image file (§3.13), or null.</summary>
        public byte[]? SpriteImageFile { get; private set; }

        /// <summary>E18.p: the pack's title image file (§3.16), or null.</summary>
        public byte[]? TitleImageFile { get; private set; }

        /// <summary>E18.q: the pack's intro image file (§3.17), or null.</summary>
        public byte[]? IntroImageFile { get; private set; }

        /// <summary>E22.c: the pack's stadium image file (§3.18), or null.</summary>
        public byte[]? StadiumImageFile { get; private set; }

        /// <summary>E16.a: kit files (§3.14) in manifest order, with their bytes (presentation hash).</summary>
        public IReadOnlyList<(IReadOnlyList<KitEntry> Kits, byte[] Bytes)> KitFiles { get; private set; } = Array.Empty<(IReadOnlyList<KitEntry>, byte[])>();

        /// <summary>E16.b: sprite sheets (§3.15) in manifest order, with their bytes (presentation hash).</summary>
        /// <summary>E7.j: the pack's team files in manifest order (§3.5).</summary>
        public IReadOnlyList<TeamFile> TeamFiles { get; private set; } = Array.Empty<TeamFile>();

        /// <summary>E7.u: team art files (kind <c>team-art</c>, §3.5) in manifest order: path and bytes (presentation hash).</summary>
        public IReadOnlyList<(string Path, byte[] Bytes)> TeamArtFiles { get; private set; } = Array.Empty<(string, byte[])>();

        /// <summary>E27.g: custom super files (kind <c>super</c>, §3.6) in manifest order (gameplay hash).</summary>
        public IReadOnlyList<(SuperFile File, byte[] Bytes)> SuperFiles { get; private set; } = Array.Empty<(SuperFile, byte[])>();

        /// <summary>E27.g: custom super art PNGs (kind <c>super-art</c>, §3.6) in manifest order: path and bytes (presentation hash).</summary>
        public IReadOnlyList<(string Path, byte[] Bytes)> SuperArtFiles { get; private set; } = Array.Empty<(string, byte[])>();

        public IReadOnlyList<(SpriteSheet Sheet, byte[] Bytes)> SpriteSheetFiles { get; private set; } = Array.Empty<(SpriteSheet, byte[])>();

        public IReadOnlyList<(IReadOnlyDictionary<string, byte[]> Glyphs, byte[] Bytes)> FontFiles { get; private set; } = Array.Empty<(IReadOnlyDictionary<string, byte[]>, byte[])>();

        public PackManifest Manifest { get; }
        public string Location { get; }
        /// <summary>Base packs: the PRG ranges (sorted, not overlapping).</summary>
        public IReadOnlyList<PrgRange> PrgRanges { get; }
        /// <summary>Base packs: the whole CHR ROM.</summary>
        public byte[]? Chr { get; }
        public byte[]? SystemPalette { get; }
        /// <summary>Mods: byte writes in manifest order.</summary>
        public IReadOnlyList<PackPatch> Patches { get; }
        /// <summary>Base packs: PRG bytes the APU plays as DMC samples (§3.9, E8.e); not read by Core.</summary>
        public IReadOnlyList<PrgRange> DmcSamples { get; }
        /// <summary>Text tables (§3.10, E15.a) in manifest order, with their file bytes (presentation hash).</summary>
        public IReadOnlyList<(TextTable Table, byte[] Bytes)> TextFiles { get; }

        /// <summary>Loads a pack folder or a <c>.kpack</c> zip and verifies it.</summary>
        public static ContentPack Load(string path) => Load(PackFiles.Open(path));

        public static ContentPack Load(PackFiles files)
        {
            byte[] manifestBytes = files.Read("manifest.json")
                ?? throw new PackValidationException(PackError.ManifestMissing, null, "manifest.json", $"no manifest.json in '{files.Location}'");
            PackManifest m = PackManifest.Parse(manifestBytes);
            if (m.IsBase && m.RomSha256 != null && !string.Equals(m.RomSha256, ClassicRomImage.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new PackValidationException(PackError.RomMismatch, m.Id, "manifest.json", $"source.romSha256 {m.RomSha256} is not the supported ROM {ClassicRomImage.ExpectedSha256}");

            long total = 0;
            var data = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (PackFileEntry e in m.Files)
            {
                byte[] bytes = files.Read(e.Path) ?? throw new PackValidationException(PackError.FileMissing, m.Id, e.Path, "listed in the manifest but not in the pack");
                total += bytes.Length;
                if (total > PackFiles.MaxTotalBytes) throw new PackValidationException(PackError.LimitExceeded, m.Id, e.Path, "pack larger than 64 MiB");
                if (bytes.Length != e.Size) throw new PackValidationException(PackError.SizeMismatch, m.Id, e.Path, $"{bytes.Length} bytes, manifest says {e.Size}");
                string sha = Hex(SHA256.HashData(bytes));
                if (sha != e.Sha256) throw new PackValidationException(PackError.HashMismatch, m.Id, e.Path, $"SHA-256 {sha}, manifest says {e.Sha256}");
                data[e.Path] = bytes;
            }

            var prg = new List<PrgRange>();
            var dmc = new List<PrgRange>();
            byte[]? chr = null, palette = null;
            var patches = new List<PackPatch>();
            var text = new List<(TextTable, byte[])>();
            var fonts = new List<(IReadOnlyDictionary<string, byte[]>, byte[])>();
            byte[]? sound = null, sprites = null, title = null, intro = null, stadium = null;
            var kits = new List<(IReadOnlyList<KitEntry>, byte[])>();
            var sheets = new List<(SpriteSheet, byte[])>();
            var teamArt = new List<(string, byte[])>();
            var teams = new List<TeamFile>();
            var supers = new List<(SuperFile, byte[])>();
            var superArt = new List<(string, byte[])>();
            foreach (PackFileEntry e in m.Files)
            {
                byte[] bytes = data[e.Path];
                switch (e.Kind)
                {
                    case "prg-ranges":
                        BaseOnly(m, e);
                        if (prg.Count > 0) throw new PackValidationException(PackError.RangeInvalid, m.Id, e.Path, "a pack has one prg-ranges file");
                        PackFileEntry? index = m.Files.FirstOrDefault(f => f.Path == e.Index);
                        if (index == null || index.Kind != "prg-index") throw new PackValidationException(PackError.FileMissing, m.Id, e.Index, "the prg-ranges index must be listed with kind prg-index");
                        prg.AddRange(ParseRanges(m.Id, e.Index!, data[e.Index!], bytes));
                        break;
                    case "prg-index":
                    case "dmc-index":
                        BaseOnly(m, e);
                        break;
                    case "dmc-samples":
                        BaseOnly(m, e);
                        if (dmc.Count > 0) throw new PackValidationException(PackError.RangeInvalid, m.Id, e.Path, "a pack has one dmc-samples file");
                        PackFileEntry? dmcIndex = m.Files.FirstOrDefault(f => f.Path == e.Index);
                        if (dmcIndex == null || dmcIndex.Kind != "dmc-index") throw new PackValidationException(PackError.FileMissing, m.Id, e.Index, "the dmc-samples index must be listed with kind dmc-index");
                        dmc.AddRange(ParseRanges(m.Id, e.Index!, data[e.Index!], bytes));
                        break;
                    case "chr":
                        BaseOnly(m, e);
                        if (bytes.Length != ChrBytes) throw new PackValidationException(PackError.InvalidValue, m.Id, e.Path, $"CHR must be {ChrBytes} bytes");
                        chr = bytes;
                        break;
                    case "system-palette":
                        if (bytes.Length != PaletteBytes) throw new PackValidationException(PackError.InvalidValue, m.Id, e.Path, $"a system palette is {PaletteBytes} bytes (64 x RGB)");
                        palette = bytes;
                        break;
                    case "patch":
                        if (m.IsBase) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "patch files belong to mods");
                        patches.AddRange(ParsePatches(m.Id, e.Path, bytes));
                        break;
                    case "font":
                        fonts.Add((PixelFont.Parse(bytes, m.Id, e.Path), bytes));
                        break;
                    case "text":
                        text.Add((TextTable.Parse(bytes, m.Id, e.Path), bytes));
                        break;
                    case "sound-image":
                        T358Music.Parse(bytes, m.Id, e.Path);
                        if (sound != null) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "a pack has one sound image");
                        sound = bytes;
                        break;
                    case "sprite-image":
                        T358Sprites.Parse(bytes, m.Id, e.Path);
                        if (sprites != null) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "a pack has one sprite image");
                        sprites = bytes;
                        break;
                    case "title-image":
                        T358Title.Parse(bytes, m.Id, e.Path);
                        if (title != null) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "a pack has one title image");
                        title = bytes;
                        break;
                    case "intro-image":
                        T358Intro.Parse(bytes, m.Id, e.Path);
                        if (intro != null) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "a pack has one intro image");
                        intro = bytes;
                        break;
                    case "stadium-image":
                        T358Stadium.Parse(bytes, m.Id, e.Path);
                        if (stadium != null) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "a pack has one stadium image");
                        stadium = bytes;
                        break;
                    case "kits":
                        kits.Add((KitFile.Parse(bytes, m.Id, e.Path), bytes));
                        break;
                    case "team":
                        if (m.IsBase) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "the base pack's teams are built from the ROM (§3.5)");
                        TeamFile team = TeamFile.Parse(bytes, m.Id, e.Path);
                        if (teams.Any(t => t.Id == team.Id)) throw new PackValidationException(PackError.DuplicateTeam, m.Id, e.Path, $"team '{team.Id}' is defined twice in the pack");
                        teams.Add(team);
                        break;
                    case "team-art":
                        if (m.IsBase) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "the base pack's art is its sprite image (§3.13)");
                        try { Kunio.Game.Core.Sprites.TeamArt.Parse(bytes); }
                        catch (FormatException x) { throw new PackValidationException(PackError.InvalidValue, m.Id, e.Path, x.Message); }
                        teamArt.Add((e.Path, bytes));
                        break;
                    case "super":
                        if (m.IsBase) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "custom supers are mod content (§3.6)");
                        SuperFile super = SuperFile.Parse(bytes, m.Id, e.Path);
                        if (supers.Any(t => t.Item1.Id == super.Id)) throw new PackValidationException(PackError.InvalidValue, m.Id, e.Path, $"super '{super.Id}' is defined twice in the pack");
                        supers.Add((super, bytes));
                        break;
                    case "super-art":
                        if (m.IsBase) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, "custom supers are mod content (§3.6)");
                        superArt.Add((e.Path, bytes));
                        break;
                    case "sprite-sheet":
                        sheets.Add((SpriteSheet.Parse(bytes, e.ChrTile!.Value, m.Id, e.Path), bytes));
                        break;
                    default:
                        throw new PackValidationException(PackError.KindNotSupported, m.Id, e.Path, $"file kind '{e.Kind}' is reserved in format 1; its content is defined by a later task (E7.c-f) and this loader cannot apply it yet");
                }
            }
            if (m.IsBase && prg.Count == 0) throw new PackValidationException(PackError.FileMissing, m.Id, null, "a base pack needs a prg-ranges file");
            if (m.IsBase && chr == null) throw new PackValidationException(PackError.FileMissing, m.Id, null, "a base pack needs a chr file");
            if (text.GroupBy(t => t.Item1.Language).Any(g => g.Count() > 1))
                throw new PackValidationException(PackError.ManifestInvalid, m.Id, null, "a pack has one text file per language");
            return new ContentPack(m, files.Location, prg, chr, palette, patches, dmc, text) { FontFiles = fonts, SoundImageFile = sound, SpriteImageFile = sprites, TitleImageFile = title, IntroImageFile = intro, StadiumImageFile = stadium, KitFiles = kits, SpriteSheetFiles = sheets, TeamFiles = teams, TeamArtFiles = teamArt, SuperFiles = CheckArt(m.Id, supers, superArt), SuperArtFiles = superArt };
        }

        // E27.g: every super's art is a super-art file of the pack laid out as the super says (§3.6).
        private static List<(SuperFile, byte[])> CheckArt(string packId, List<(SuperFile File, byte[] Bytes)> supers, List<(string Path, byte[] Bytes)> art)
        {
            foreach ((SuperFile f, _) in supers)
            {
                if (f.ArtFile == null) continue;
                byte[]? png = art.FirstOrDefault(a => a.Path == f.ArtFile).Bytes;
                if (png == null) throw new PackValidationException(PackError.FileMissing, packId, f.Path, $"art file '{f.ArtFile}' is not a super-art file of the pack");
                try { SuperArt.Decode(png, f.ArtLayout!); }
                catch (FormatException x) { throw new PackValidationException(PackError.InvalidValue, packId, f.ArtFile, x.Message); }
            }
            return supers;
        }

        /// <summary>
        /// Applies <paramref name="mods"/> (in this order) over <paramref name="basePack"/> (docs/CONTENT_PACKS.md §4–§6)
        /// and builds the sparse ROM and the hashes.
        /// </summary>
        public static ResolvedContent Resolve(ContentPack basePack, IEnumerable<ContentPack> mods)
        {
            if (basePack is null) throw new ArgumentNullException(nameof(basePack));
            var order = new List<ContentPack> { basePack };
            order.AddRange(mods ?? throw new ArgumentNullException(nameof(mods)));
            if (!basePack.Manifest.IsBase) throw new PackValidationException(PackError.BaseMissing, basePack.Manifest.Id, null, "the first pack must be a base pack");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < order.Count; i++)
            {
                PackManifest m = order[i].Manifest;
                if (i > 0 && m.IsBase) throw new PackValidationException(PackError.SeveralBases, m.Id, null, $"only one base pack can be loaded ('{basePack.Manifest.Id}' is the base)");
                if (!ids.Add(m.Id)) throw new PackValidationException(PackError.DuplicateId, m.Id, null, "two loaded packs have this id");
                foreach (PackRequirement r in m.Requires)
                {
                    bool met = order.Take(i).Any(p => p.Manifest.Id == r.Id && PackVersion.Satisfies(p.Manifest.Version, r.Range, m.Id));
                    if (!met) throw new PackValidationException(PackError.MissingRequirement, m.Id, "manifest.json", $"requires '{r.Id}' {r.Range}, not met by an earlier pack ({string.Join(", ", order.Take(i).Select(p => $"{p.Manifest.Id}@{p.Manifest.Version}"))})");
                }
            }

            var prg = new byte[ClassicPrgRom.Size];
            var present = new bool[ClassicPrgRom.Size];
            foreach (PrgRange r in basePack.PrgRanges)
            {
                r.Bytes.CopyTo(prg, r.Start);
                for (int i = 0; i < r.Bytes.Length; i++) present[r.Start + i] = true;
            }
            byte[] chr = (byte[])basePack.Chr!.Clone();
            byte[]? palette = basePack.SystemPalette;

            // Override tracking: which mod (index in order, 0 = none) wrote each byte last.
            var prgOwner = new int[ClassicPrgRom.Size];
            var chrOwner = new int[ChrBytes];
            var conflicts = new Dictionary<(int, int), int>();
            for (int i = 1; i < order.Count; i++)
            {
                ContentPack mod = order[i];
                foreach (PackPatch p in mod.Patches)
                {
                    byte[] target = p.Chr ? chr : prg;
                    int[] owner = p.Chr ? chrOwner : prgOwner;
                    for (int k = 0; k < p.Bytes.Length; k++)
                    {
                        int o = p.Start + k;
                        if (!p.Chr && !present[o])
                            throw new PackValidationException(PackError.PatchOutsideBase, mod.Manifest.Id, p.File, $"PRG 0x{o:X5} is not in the base pack's ranges; a mod cannot add readable bytes");
                        if (owner[o] != 0 && owner[o] != i)
                            conflicts[(owner[o], i)] = conflicts.TryGetValue((owner[o], i), out int c) ? c + 1 : 1;
                        target[o] = p.Bytes[k];
                        owner[o] = i;
                    }
                }
                if (mod.SystemPalette != null) palette = mod.SystemPalette;
            }
            var warnings = conflicts.OrderBy(c => c.Key).Select(c => new PackWarning("OverrideConflict",
                $"{c.Value} byte(s) written by '{order[c.Key.Item1].Manifest.Id}' are overwritten by '{order[c.Key.Item2].Manifest.Id}'")).ToList();

            var ranges = new List<(int Kind, int Start, byte[] Bytes)>();
            foreach ((int start, int length) in Runs(present)) ranges.Add((ClassicPrgRom.RangePrg, start, prg.AsSpan(start, length).ToArray()));
            ranges.Add((ClassicPrgRom.RangeChr, 0, chr));
            ClassicPrgRom rom = ClassicPrgRom.FromRanges(ranges);

            // The classic teams read the ROM's rows: built when first used unless a mod has teams (their records are in the hash).
            var modTeams = order.Skip(1).Select(p => (p.Manifest.Id, p.TeamFiles)).ToList();
            var modSupers = order.Skip(1).Select(p => (p.Manifest.Id, (IReadOnlyList<SuperFile>)p.SuperFiles.Select(f => f.File).ToList())).ToList();
            byte[]? Art(string pack, string path) => order.FirstOrDefault(p => p.Manifest.Id == pack)?.TeamArtFiles.FirstOrDefault(a => a.Path == path).Bytes;
            byte[]? SuperArtOf(string pack, string path) => order.FirstOrDefault(p => p.Manifest.Id == pack)?.SuperArtFiles.FirstOrDefault(a => a.Path == path).Bytes;
            var registry = new Lazy<TeamRegistry>(() => TeamRegistry.Build(rom, basePack.Manifest.Id, modTeams, Art, modSupers, SuperArtOf));
            // E27.g: the supers' canonical values follow the teams (a team's record already holds the supers its characters use).
            string gameplay = modTeams.Any(t => t.TeamFiles.Count > 0) || modSupers.Any(s => s.Item2.Count > 0)
                ? GameplayHash(prg, present, chr, registry.Value.ModTeams.Select(t => (t.StableId, t.Record.Canonical()))
                    .Concat(registry.Value.Supers.Select(x => ("super " + x.StableId, x.Super.Canonical()))))
                : GameplayHash(prg, present, chr);
            var text = order.SelectMany(p => p.TextFiles).ToList();
            var fonts = order.SelectMany(p => p.FontFiles).ToList();
            byte[]? sound = order.Select(p => p.SoundImageFile).LastOrDefault(f => f != null);   // a later pack's replaces
            byte[]? sprites = order.Select(p => p.SpriteImageFile).LastOrDefault(f => f != null);
            byte[]? title = order.Select(p => p.TitleImageFile).LastOrDefault(f => f != null);
            byte[]? intro = order.Select(p => p.IntroImageFile).LastOrDefault(f => f != null);
            byte[]? stadium = order.Select(p => p.StadiumImageFile).LastOrDefault(f => f != null);
            var kits = order.SelectMany(p => p.KitFiles).ToList();
            var sheets = order.SelectMany(p => p.SpriteSheetFiles).ToList();
            var artwork = order.SelectMany(p => p.TeamArtFiles).Concat(order.SelectMany(p => p.SuperArtFiles)).Select(a => a.Bytes).ToList();
            if (registry.IsValueCreated)
                foreach (var team in registry.Value.ModTeams)
                    if (team.Record.CustomSkills.Count > 0) artwork.Add(SkillDraft.Artwork(team.Record.CustomSkills));
            string presentation = PresentationHash(palette, chr, basePack.DmcSamples, text, fonts.Select(f => f.Bytes).ToList(), sound, sprites,
                kits.Select(k => k.Bytes).ToList(), sheets.Select(s => (s.Sheet.FirstTile, s.Bytes)).ToList(), title, intro, stadium,
                artwork);
            string list = string.Join(", ", order.Select(p => $"{p.Manifest.Id}@{p.Manifest.Version}"));
            return new ResolvedContent(rom, chr, palette, gameplay, presentation, list, warnings, basePack.DmcSamples, text.Select(t => t.Table).ToList())
            {
                Fonts = fonts.Select(f => f.Glyphs).ToList(),
                SoundImage = sound,
                SpriteImage = sprites,
                TitleImage = title,
                IntroImage = intro,
                StadiumImage = stadium,
                Kits = kits.SelectMany(k => k.Kits).Where(k => k.Name.Length == 0).ToList(),
                AllKits = kits.SelectMany(k => k.Kits).ToList(),
                SpriteSheets = sheets.Select(s => s.Sheet).ToList(),
                LazyTeams = registry,
            };
        }

        /// <summary>Loads a base pack and mods by path and resolves them in this order.</summary>
        public static ResolvedContent LoadSet(string basePath, params string[] modPaths) =>
            Resolve(Load(basePath), modPaths.Select(Load).ToList());

        /// <summary>§6 gameplay hash: every maximal run of present PRG bytes, then the gameplay CHR.</summary>
        public static string GameplayHash(byte[] prg, bool[] present, byte[] chr) => GameplayHash(prg, present, chr, Array.Empty<(string, byte[])>());

        /// <summary>§6 with the mod teams (E7.j): after the CHR, each mod team's stable id and canonical record in registry order.</summary>
        public static string GameplayHash(byte[] prg, bool[] present, byte[] chr, IEnumerable<(string Id, byte[] Record)> teams)
        {
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            sha.AppendData(Encoding.ASCII.GetBytes("KNPK-GAMEPLAY-1\n"));
            foreach ((int start, int length) in Runs(present))
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"prg {start:X5} {length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(prg, start, length);
            }
            sha.AppendData(Encoding.ASCII.GetBytes($"chr {chr.Length.ToString(CultureInfo.InvariantCulture)}\n"));
            sha.AppendData(chr);
            foreach ((string id, byte[] record) in teams)
            {
                sha.AppendData(Encoding.UTF8.GetBytes($"team {id} {record.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(record);
            }
            return Hex(sha.GetHashAndReset());
        }

        /// <summary>§6 presentation hash: system palette and presentation CHR (music/sfx join with E7.e).</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr) => PresentationHash(palette, chr, Array.Empty<PrgRange>());

        /// <summary>§6 presentation hash with the DMC sample ranges (§3.9) after the CHR.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc) =>
            PresentationHash(palette, chr, dmc, Array.Empty<(TextTable, byte[])>());

        /// <summary>§6 presentation hash with the text files (§3.10) last, in load order; without text files it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text) =>
            PresentationHash(palette, chr, dmc, text, Array.Empty<byte[]>());

        /// <summary>§6 presentation hash with the font files (§3.11) after the text files; without fonts it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts) => PresentationHash(palette, chr, dmc, text, fonts, null);

        /// <summary>§6 presentation hash with the sound image (§3.12) last; without one it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage) => PresentationHash(palette, chr, dmc, text, fonts, soundImage, null);

        /// <summary>§6 presentation hash with the sprite image (§3.13) after the sound image; without one it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage, byte[]? spriteImage) =>
            PresentationHash(palette, chr, dmc, text, fonts, soundImage, spriteImage, Array.Empty<byte[]>());

        /// <summary>§6 presentation hash with the kit files (§3.14) last, in load order; without kit files it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage, byte[]? spriteImage, IReadOnlyList<byte[]> kits) =>
            PresentationHash(palette, chr, dmc, text, fonts, soundImage, spriteImage, kits, Array.Empty<(int, byte[])>());

        /// <summary>§6 presentation hash with the sprite sheets (§3.15) last, in load order; without sheets it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage, byte[]? spriteImage, IReadOnlyList<byte[]> kits, IReadOnlyList<(int ChrTile, byte[] Bytes)> sheets) =>
            PresentationHash(palette, chr, dmc, text, fonts, soundImage, spriteImage, kits, sheets, null);

        /// <summary>§6 presentation hash with the title image (§3.16) last; without one it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage, byte[]? spriteImage, IReadOnlyList<byte[]> kits, IReadOnlyList<(int ChrTile, byte[] Bytes)> sheets,
            byte[]? titleImage) =>
            PresentationHash(palette, chr, dmc, text, fonts, soundImage, spriteImage, kits, sheets, titleImage, null);

        /// <summary>§6 presentation hash with the intro image (§3.17) last; without one it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage, byte[]? spriteImage, IReadOnlyList<byte[]> kits, IReadOnlyList<(int ChrTile, byte[] Bytes)> sheets,
            byte[]? titleImage, byte[]? introImage) =>
            PresentationHash(palette, chr, dmc, text, fonts, soundImage, spriteImage, kits, sheets, titleImage, introImage, null);

        /// <summary>§6 presentation hash with the stadium image (§3.18) last; without one it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage, byte[]? spriteImage, IReadOnlyList<byte[]> kits, IReadOnlyList<(int ChrTile, byte[] Bytes)> sheets,
            byte[]? titleImage, byte[]? introImage, byte[]? stadiumImage) =>
            PresentationHash(palette, chr, dmc, text, fonts, soundImage, spriteImage, kits, sheets, titleImage, introImage, stadiumImage, Array.Empty<byte[]>());

        /// <summary>E7.u: §6 presentation hash with the team art files (§3.5) last, in load order; without them it is the hash above.</summary>
        public static string PresentationHash(byte[]? palette, byte[] chr, IReadOnlyList<PrgRange> dmc, IReadOnlyList<(TextTable Table, byte[] Bytes)> text,
            IReadOnlyList<byte[]> fonts, byte[]? soundImage, byte[]? spriteImage, IReadOnlyList<byte[]> kits, IReadOnlyList<(int ChrTile, byte[] Bytes)> sheets,
            byte[]? titleImage, byte[]? introImage, byte[]? stadiumImage, IReadOnlyList<byte[]> teamArt)
        {
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            sha.AppendData(Encoding.ASCII.GetBytes("KNPK-PRESENT-1\n"));
            if (palette != null)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"system-palette 0 {palette.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(palette);
            }
            sha.AppendData(Encoding.ASCII.GetBytes($"chr 0 {chr.Length.ToString(CultureInfo.InvariantCulture)}\n"));
            sha.AppendData(chr);
            foreach (PrgRange r in dmc.OrderBy(d => d.Start))
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"dmc-samples {r.Start:X5} {r.Bytes.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(r.Bytes);
            }
            foreach ((TextTable table, byte[] bytes) in text)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"text {table.Language} {bytes.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(bytes);
            }
            foreach (byte[] font in fonts)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"font 0 {font.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(font);
            }
            if (soundImage != null)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"sound-image 0 {soundImage.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(soundImage);
            }
            if (spriteImage != null)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"sprite-image 0 {spriteImage.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(spriteImage);
            }
            foreach (byte[] kit in kits)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"kits 0 {kit.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(kit);
            }
            foreach ((int tile, byte[] sheet) in sheets)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"sprite-sheet {tile.ToString(CultureInfo.InvariantCulture)} {sheet.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(sheet);
            }
            if (titleImage != null)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"title-image 0 {titleImage.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(titleImage);
            }
            if (introImage != null)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"intro-image 0 {introImage.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(introImage);
            }
            if (stadiumImage != null)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"stadium-image 0 {stadiumImage.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(stadiumImage);
            }
            foreach (byte[] art in teamArt)
            {
                sha.AppendData(Encoding.ASCII.GetBytes($"team-art 0 {art.Length.ToString(CultureInfo.InvariantCulture)}\n"));
                sha.AppendData(art);
            }
            return Hex(sha.GetHashAndReset());
        }

        private static IEnumerable<(int Start, int Length)> Runs(bool[] present)
        {
            for (int i = 0; i < present.Length;)
            {
                if (!present[i]) { i++; continue; }
                int start = i;
                while (i < present.Length && present[i]) i++;
                yield return (start, i - start);
            }
        }

        private static void BaseOnly(PackManifest m, PackFileEntry e)
        {
            if (!m.IsBase) throw new PackValidationException(PackError.ManifestInvalid, m.Id, e.Path, $"kind '{e.Kind}' belongs to base packs; mods change bytes with patch files");
        }

        private static List<PrgRange> ParseRanges(string id, string indexPath, byte[] index, byte[] blob)
        {
            var result = new List<PrgRange>();
            JsonElement root = ParseJson(id, indexPath, index);
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("ranges", out JsonElement ranges) || ranges.ValueKind != JsonValueKind.Array)
                throw new PackValidationException(PackError.RangeInvalid, id, indexPath, "expected {\"ranges\": [...]}");
            foreach (JsonProperty p in root.EnumerateObject())
                if (p.Name != "ranges") throw new PackValidationException(PackError.UnknownField, id, indexPath, $"unknown field '/{p.Name}'");
            int expectedOffset = 0, previousEnd = 0, n = 0;
            foreach (JsonElement r in ranges.EnumerateArray())
            {
                string at = $"/ranges/{n++}";
                if (r.ValueKind != JsonValueKind.Object) throw new PackValidationException(PackError.RangeInvalid, id, indexPath, $"'{at}' must be an object");
                foreach (JsonProperty p in r.EnumerateObject())
                    if (p.Name != "start" && p.Name != "length" && p.Name != "offset") throw new PackValidationException(PackError.UnknownField, id, indexPath, $"unknown field '{at}/{p.Name}'");
                int start = HexOffset(id, indexPath, r, at);
                int length = Int(id, indexPath, r, "length", at);
                int offset = Int(id, indexPath, r, "offset", at);
                if (length < 1) throw new PackValidationException(PackError.RangeInvalid, id, indexPath, $"'{at}' length must be at least 1");
                if (start < previousEnd) throw new PackValidationException(PackError.RangeInvalid, id, indexPath, $"'{at}' 0x{start:X5} is unsorted or overlaps the previous range (ends at 0x{previousEnd:X5})");
                if (start + length > ClassicPrgRom.Size) throw new PackValidationException(PackError.RangeInvalid, id, indexPath, $"'{at}' ends after PRG 0x1FFFF");
                if (offset != expectedOffset) throw new PackValidationException(PackError.RangeInvalid, id, indexPath, $"'{at}' offset {offset}, expected {expectedOffset} (ranges are consecutive in prg.bin)");
                if (offset + length > blob.Length) throw new PackValidationException(PackError.RangeInvalid, id, indexPath, $"'{at}' reads past the end of the ranges file");
                result.Add(new PrgRange(start, blob.AsSpan(offset, length).ToArray()));
                previousEnd = start + length;
                expectedOffset = offset + length;
            }
            if (expectedOffset != blob.Length) throw new PackValidationException(PackError.RangeInvalid, id, indexPath, $"ranges cover {expectedOffset} bytes, the ranges file has {blob.Length}");
            return result;
        }

        private static List<PackPatch> ParsePatches(string id, string path, byte[] json)
        {
            var result = new List<PackPatch>();
            JsonElement root = ParseJson(id, path, json);
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("patches", out JsonElement list) || list.ValueKind != JsonValueKind.Array)
                throw new PackValidationException(PackError.ManifestInvalid, id, path, "expected {\"patches\": [...]}");
            foreach (JsonProperty p in root.EnumerateObject())
                if (p.Name != "patches") throw new PackValidationException(PackError.UnknownField, id, path, $"unknown field '/{p.Name}'");
            int n = 0;
            foreach (JsonElement e in list.EnumerateArray())
            {
                string at = $"/patches/{n++}";
                if (e.ValueKind != JsonValueKind.Object) throw new PackValidationException(PackError.ManifestInvalid, id, path, $"'{at}' must be an object");
                foreach (JsonProperty p in e.EnumerateObject())
                    if (p.Name != "target" && p.Name != "start" && p.Name != "bytes" && p.Name != "note") throw new PackValidationException(PackError.UnknownField, id, path, $"unknown field '{at}/{p.Name}'");
                string target = e.TryGetProperty("target", out JsonElement t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "";
                if (target != "prg" && target != "chr") throw new PackValidationException(PackError.InvalidValue, id, path, $"'{at}/target' must be \"prg\" or \"chr\"");
                int start = HexOffset(id, path, e, at);
                byte[] bytes = HexBytes(id, path, e, at);
                int size = target == "prg" ? ClassicPrgRom.Size : ChrBytes;
                if (start + bytes.Length > size) throw new PackValidationException(PackError.PatchOutsideBase, id, path, $"'{at}' ends after the {target.ToUpperInvariant()} ROM");
                result.Add(new PackPatch(target == "chr", start, bytes, path));
            }
            return result;
        }

        private static JsonElement ParseJson(string id, string path, byte[] json)
        {
            if (json.Length > MaxJsonBytes) throw new PackValidationException(PackError.LimitExceeded, id, path, "JSON file larger than 4 MiB");
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 });
                return doc.RootElement.Clone();
            }
            catch (JsonException e) { throw new PackValidationException(PackError.ManifestInvalid, id, path, $"not valid JSON: {e.Message}"); }
        }

        private static int HexOffset(string id, string path, JsonElement e, string at)
        {
            if (e.TryGetProperty("start", out JsonElement s) && s.ValueKind == JsonValueKind.String)
            {
                string text = s.GetString()!;
                if (text.StartsWith("0x", StringComparison.Ordinal) && text.Length > 2 && text.Length <= 7
                    && int.TryParse(text.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
                    return value;
            }
            throw new PackValidationException(PackError.InvalidValue, id, path, $"'{at}/start' must be a hex string such as \"0x1C000\"");
        }

        private static int Int(string id, string path, JsonElement e, string field, string at)
        {
            if (e.TryGetProperty(field, out JsonElement v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int value)) return value;
            throw new PackValidationException(PackError.InvalidValue, id, path, $"'{at}/{field}' must be an integer");
        }

        private static byte[] HexBytes(string id, string path, JsonElement e, string at)
        {
            if (e.TryGetProperty("bytes", out JsonElement b) && b.ValueKind == JsonValueKind.String)
            {
                string[] parts = b.GetString()!.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 1 && parts.Length <= 4096 && parts.All(x => x.Length == 2 && Uri.IsHexDigit(x[0]) && Uri.IsHexDigit(x[1])))
                    return parts.Select(x => byte.Parse(x, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)).ToArray();
            }
            throw new PackValidationException(PackError.InvalidValue, id, path, $"'{at}/bytes' must be 1..4096 space-separated hex pairs");
        }

        internal static string Hex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte x in bytes) sb.Append(x.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    /// <summary>The loaded set after §5: the sparse ROM Core runs on, presentation assets and the §6 hashes.</summary>
    public sealed class ResolvedContent
    {
        internal ResolvedContent(ClassicPrgRom rom, byte[] chr, byte[]? palette, string gameplayHash, string presentationHash, string packList, IReadOnlyList<PackWarning> warnings,
            IReadOnlyList<PrgRange> dmc, IReadOnlyList<TextTable> text)
        {
            Text = text;
            Rom = rom; PresentationChr = chr; SystemPalette = palette; GameplayHash = gameplayHash;
            PresentationHash = presentationHash; PackList = packList; Warnings = warnings; DmcSamples = dmc;
        }

        /// <summary>The packs' text tables in load order (§3.10); <see cref="Strings.Create"/> puts them over the built-in text.</summary>
        public IReadOnlyList<TextTable> Text { get; }

        /// <summary>The packs' font glyphs in load order (§3.11); <see cref="PixelFont.Create"/> puts them over the built-in glyphs.</summary>
        public IReadOnlyList<IReadOnlyDictionary<string, byte[]>> Fonts { get; internal set; } = Array.Empty<IReadOnlyDictionary<string, byte[]>>();

        /// <summary>E14.h.5: the sound image file (§3.12: table address, then $6000-$BFFF), or null.</summary>
        public byte[]? SoundImage { get; internal set; }

        /// <summary>E16.c: the sprite image file (§3.13, <see cref="Kunio.Game.Core.Sprites.T358SpriteImage"/>), or null.</summary>
        public byte[]? SpriteImage { get; internal set; }

        /// <summary>E18.p: the title image file (§3.16, <see cref="T358Title"/>), or null.</summary>
        public byte[]? TitleImage { get; internal set; }

        /// <summary>E22.c: the stadium image file (§3.18, <see cref="T358Stadium"/>), or null.</summary>
        public byte[]? StadiumImage { get; internal set; }

        /// <summary>E18.q: the intro image file (§3.17, <see cref="T358Intro"/>), or null.</summary>
        public byte[]? IntroImage { get; internal set; }

        /// <summary>E16.a: the packs' default kit entries (§3.14, no <c>name</c>) in load order; a later entry's colours replace an earlier
        /// one's role by role. E20.b: named kits are in <see cref="AllKits"/>.</summary>
        public IReadOnlyList<KitEntry> Kits { get; internal set; } = Array.Empty<KitEntry>();

        /// <summary>E20.b: every kit entry of the packs, default and named, in load order.</summary>
        public IReadOnlyList<KitEntry> AllKits { get; internal set; } = Array.Empty<KitEntry>();

        /// <summary>E20.b: the kits team <paramref name="team"/> offers (its field-player kits): "" (the default) first, then the named
        /// ones in order of first appearance in load order.</summary>
        public IReadOnlyList<string> KitNames(int team)
        {
            var names = new List<string> { "" };
            foreach (KitEntry e in AllKits)
                if (e.Team == team && !e.Keeper && !names.Contains(e.Name)) names.Add(e.Name);
            return names;
        }

        /// <summary>E20.b: the colours of kit <paramref name="name"/> of a team's field players or keeper: its entries merged role by
        /// role in load order (a role no entry sets is absent: the original's colour). A keeper kit the team does not have by that name
        /// is its default keeper kit.</summary>
        public IReadOnlyDictionary<string, KitValue> KitOf(int team, bool keeper, string name)
        {
            if (name is null) throw new ArgumentNullException(nameof(name));
            if (keeper && name.Length > 0 && !AllKits.Any(e => e.Team == team && e.Keeper && e.Name == name)) name = "";
            var colours = new Dictionary<string, KitValue>(StringComparer.Ordinal);
            foreach (KitEntry e in AllKits)
                if (e.Team == team && e.Keeper == keeper && e.Name == name)
                    foreach (KeyValuePair<string, KitValue> c in e.Colours) colours[c.Key] = c.Value;
            return colours;
        }

        /// <summary>E16.b: the packs' sprite sheets (§3.15) in load order; a later sheet's tile replaces an earlier one's.</summary>
        public IReadOnlyList<SpriteSheet> SpriteSheets { get; internal set; } = Array.Empty<SpriteSheet>();

        /// <summary>DMC sample bytes of the base pack (§3.9): PRG offset ranges the APU plays, not read by Core.</summary>
        public IReadOnlyList<PrgRange> DmcSamples { get; }

        /// <summary>A DMC fetch at a PRG offset: true with the byte when the samples hold it.</summary>
        public bool TryReadSample(int prgOffset, out byte value)
        {
            foreach (PrgRange r in DmcSamples)
            {
                if (prgOffset >= r.Start && prgOffset < r.Start + r.Bytes.Length) { value = r.Bytes[prgOffset - r.Start]; return true; }
            }
            value = 0;
            return false;
        }

        /// <summary>Sparse ROM for Core (<see cref="ClassicPrgRom.FromRanges"/>).</summary>
        public ClassicPrgRom Rom { get; }

        /// <summary>E7.j: the playable teams (§3.19).</summary>
        public TeamRegistry Teams => LazyTeams.Value;

        internal Lazy<TeamRegistry> LazyTeams { get; set; } = null!;
        /// <summary>CHR for the renderer (equal to the gameplay CHR until graphics mods exist, E7.f).</summary>
        public byte[] PresentationChr { get; }
        public byte[]? SystemPalette { get; }
        /// <summary>Lowercase hex SHA-256; peers in one match must agree (§6).</summary>
        public string GameplayHash { get; }
        public string PresentationHash { get; }
        /// <summary><c>id@version</c> in load order.</summary>
        public string PackList { get; }
        public IReadOnlyList<PackWarning> Warnings { get; }
    }
}
