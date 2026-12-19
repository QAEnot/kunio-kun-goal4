using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>
    /// E7.j: a playable team of the registry (docs/CONTENT_PACKS.md §3.19). <see cref="ClassicIndex"/> is the classic team (0-13, the
    /// numbering of <see cref="Teams"/>) whose screens and art the team shows until E7.g: the team itself for a classic team, the root
    /// of the template chain for a mod team (Japan 1 without a template). <see cref="Record"/> is what Core plays.
    /// </summary>
    public sealed class TeamEntry
    {
        internal TeamEntry(string stableId, string packId, int classicIndex, TeamRecord record)
        {
            StableId = stableId; PackId = packId; ClassicIndex = classicIndex; Record = record;
        }

        public string StableId { get; }
        public string PackId { get; }
        public int ClassicIndex { get; }
        public TeamRecord Record { get; }
        public bool IsClassic { get; internal set; }

        /// <summary>Names by language (ru, en); null for a classic team (its names are the text's <c>team.N</c>).</summary>
        public IReadOnlyDictionary<string, string>? Names { get; internal set; }

        /// <summary>The 6 characters' names by language; null entries for a classic team (text <c>player.N.M</c>).</summary>
        public IReadOnlyList<IReadOnlyDictionary<string, string>?> PlayerNames { get; internal set; } = new IReadOnlyDictionary<string, string>?[TeamFile.Characters];

        /// <summary>Points for beating the team in the series; null: the original's 05:B46C value of <see cref="ClassicIndex"/>.</summary>
        public int? SeriesPoints { get; internal set; }

        /// <summary>E7.u: the team art file's path in its pack (kind <c>team-art</c>, §3.5); null: the art of <see cref="ClassicIndex"/>.</summary>
        public string? ArtFile { get; internal set; }

        /// <summary>E7.u: the team art file's bytes (<c>TeamArt</c>), the template's when the file names none; null: the classic art.</summary>
        public byte[]? ArtData { get; internal set; }

        /// <summary>The team's name in <paramref name="text"/>'s language.</summary>
        public string Name(Strings text)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));
            if (Names == null) return text[$"team.{ClassicIndex}"];
            return Names.TryGetValue(text.Language, out string? n) ? n : Names[Strings.Fallback];
        }

        /// <summary>The record of a match side: a copy, so a match never changes the registry.</summary>
        public TeamRecord MatchRecord() => Record.Clone();
    }

    /// <summary>E27.g: a custom super of the registry (§3.6): its stable id, pack, names, Core's super and its art (null: the original
    /// ball frames).</summary>
    public sealed class SuperEntry
    {
        internal SuperEntry(string stableId, string packId, SuperFile file, byte[]? artPng)
        {
            StableId = stableId; PackId = packId; File = file; ArtPng = artPng;
        }

        public string StableId { get; }
        public string PackId { get; }
        public SuperFile File { get; }
        public Kunio.Game.Core.Shots.CustomSuper Super => File.Super;
        public byte[]? ArtPng { get; }

        /// <summary>The decoded art (null without art).</summary>
        public SuperArt? Art => _art ??= ArtPng != null && File.ArtLayout != null ? SuperArt.Decode(ArtPng, File.ArtLayout) : null;

        private SuperArt? _art;

        public string Name(Strings text) => text?.Language == "ru" ? File.NameRu : File.NameEn;
    }

    /// <summary>
    /// E7.j: the playable teams (docs/CONTENT_PACKS.md §3.19): the 14 classic teams in T358's order with stable ids
    /// <c>&lt;base&gt;/japan-1</c> …, then every mod's teams in load order and manifest order. Teams never override (§5).
    /// </summary>
    public sealed class TeamRegistry
    {
        /// <summary>The classic teams' stable names, index = <see cref="Teams"/> numbering (English names, lower case, '-').</summary>
        public static readonly IReadOnlyList<string> ClassicNames = new[]
        {
            "japan-1", "japan-2", "italy", "germany", "argentina", "brazil", "cameroon", "mexico", "mongolia", "thailand", "england",
            "guinea", "senegal", "korea",
        };

        private readonly List<TeamEntry> _entries;
        private readonly Dictionary<string, TeamEntry> _byId;
        private readonly List<SuperEntry> _supers;

        private TeamRegistry(List<TeamEntry> entries, List<SuperEntry> supers)
        {
            _entries = entries;
            _byId = entries.ToDictionary(e => e.StableId, StringComparer.Ordinal);
            _supers = supers;
        }

        public IReadOnlyList<TeamEntry> Entries => _entries;

        /// <summary>E27.g: the mods' custom supers in load order and manifest order (in the gameplay hash).</summary>
        public IReadOnlyList<SuperEntry> Supers => _supers;

        public SuperEntry? FindSuper(string stableId) => _supers.FirstOrDefault(s => s.StableId == stableId);

        /// <summary>The mod teams (in the gameplay hash).</summary>
        public IEnumerable<TeamEntry> ModTeams => _entries.Where(e => !e.IsClassic);

        public TeamEntry? Find(string stableId) => _byId.TryGetValue(stableId, out TeamEntry? e) ? e : null;

        /// <summary>The stable id of classic team <paramref name="classicIndex"/>.</summary>
        public string ClassicId(int classicIndex) => _entries[classicIndex].StableId;

        /// <summary>The teams team select offers: not <paramref name="hidden"/>; the classic 4:3 game: <paramref name="classicOnly"/>
        /// (decision 2026-12-10 a).</summary>
        public IReadOnlyList<TeamEntry> Offered(IEnumerable<string>? hidden, bool classicOnly = false)
        {
            var h = new HashSet<string>(hidden ?? Array.Empty<string>(), StringComparer.Ordinal);
            return _entries.Where(e => !h.Contains(e.StableId) && (!classicOnly || e.IsClassic)).ToList();
        }

        /// <summary>The records of a match between <paramref name="left"/> and <paramref name="right"/> (copies).</summary>
        public TeamRecord[] MatchRecords(string left, string right) =>
            new[] { Get(left).MatchRecord(), Get(right).MatchRecord() };

        /// <summary>E7.m: the looks of the registry's teams by number (<c>Lobby.TeamLooks</c>): each team's classic team.</summary>
        public byte[] Looks() => _entries.Select(e => (byte)e.ClassicIndex).ToArray();

        /// <summary>E7.m: the records of a network match whose config teams 0 and 1 play registry numbers <paramref name="mod0"/> and
        /// <paramref name="mod1"/> (-1: the config's classic team); left = the host's team. Null when both are classic.</summary>
        public TeamRecord[]? MatchRecords(MatchConfig config, ClassicPrgRom rom, int mod0, int mod1)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            if (mod0 < 0 && mod1 < 0) return null;
            if (mod0 >= _entries.Count || mod1 >= _entries.Count) throw new ArgumentOutOfRangeException(nameof(mod0), "Not a team of this registry.");
            TeamRecord[] records = MatchStarter.Records(config, rom);
            int left = config.HostTeam == 0 ? mod0 : mod1, right = config.HostTeam == 0 ? mod1 : mod0;
            if (left >= 0) records[0] = _entries[left].MatchRecord();
            if (right >= 0) records[1] = _entries[right].MatchRecord();
            return records;
        }

        private TeamEntry Get(string id) => Find(id) ?? throw new ArgumentException($"Team '{id}' is not in the registry.", nameof(id));

        /// <summary>Builds the registry: the classic teams from <paramref name="rom"/>, then the team files of
        /// <paramref name="mods"/> (pack id and its files in manifest order).</summary>
        public static TeamRegistry Build(ClassicPrgRom rom, string basePackId, IEnumerable<(string PackId, IReadOnlyList<TeamFile> Files)> mods) =>
            Build(rom, basePackId, mods, null);

        /// <summary>E7.u: <see cref="Build(ClassicPrgRom, string, IEnumerable{ValueTuple{string, IReadOnlyList{TeamFile}}})"/> with the
        /// team art files: <paramref name="art"/> gives the bytes of a pack's file (pack id, path) or null.</summary>
        public static TeamRegistry Build(ClassicPrgRom rom, string basePackId, IEnumerable<(string PackId, IReadOnlyList<TeamFile> Files)> mods,
            Func<string, string, byte[]?>? art) => Build(rom, basePackId, mods, art, null, null);

        /// <summary>E27.g: with the mods' custom supers (<paramref name="supers"/>: pack id and its super files; <paramref name="superArt"/>
        /// gives a pack's super-art bytes). A character's super ref must name a super of the set (<see cref="PackError.UnknownSuper"/>).</summary>
        public static TeamRegistry Build(ClassicPrgRom rom, string basePackId, IEnumerable<(string PackId, IReadOnlyList<TeamFile> Files)> mods,
            Func<string, string, byte[]?>? art, IEnumerable<(string PackId, IReadOnlyList<SuperFile> Files)>? supers, Func<string, string, byte[]?>? superArt)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var superEntries = new List<SuperEntry>();
            foreach ((string packId, IReadOnlyList<SuperFile> files) in supers ?? Array.Empty<(string, IReadOnlyList<SuperFile>)>())
                foreach (SuperFile f in files)
                {
                    string id = $"{packId}/{f.Id}";
                    if (superEntries.Any(s => s.StableId == id)) throw new PackValidationException(PackError.InvalidValue, packId, f.Path, $"super '{id}' is defined twice");
                    byte[]? png = f.ArtFile == null ? null : superArt?.Invoke(packId, f.ArtFile)
                        ?? throw new PackValidationException(PackError.FileMissing, packId, f.Path, $"art file '{f.ArtFile}' is not a super-art file of the pack");
                    superEntries.Add(new SuperEntry(id, packId, f, png));
                }
            var entries = new List<TeamEntry>();
            var byId = new Dictionary<string, TeamEntry>(StringComparer.Ordinal);
            for (int t = 0; t < MatchConfig.TeamCount; t++)
            {
                var e = new TeamEntry($"{basePackId}/{ClassicNames[t]}", basePackId, t, TeamRecord.FromClassic(rom, Teams.EngineTeam(t))) { IsClassic = true };
                entries.Add(e);
                byId.Add(e.StableId, e);
            }
            foreach ((string packId, IReadOnlyList<TeamFile> files) in mods)
                foreach (TeamFile f in files)
                {
                    string id = $"{packId}/{f.Id}";
                    if (byId.ContainsKey(id)) throw new PackValidationException(PackError.DuplicateTeam, packId, f.Path, $"team '{id}' is defined twice");
                    TeamEntry? template = null;
                    if (f.Template != null && !byId.TryGetValue(f.Template, out template))
                        throw new PackValidationException(PackError.UnknownTeam, packId, f.Path, $"template '{f.Template}' is not a team loaded earlier");
                    TeamEntry e = Make(rom, id, packId, f, template, superEntries);
                    if (f.ArtFile != null)
                        e.ArtData = art?.Invoke(packId, f.ArtFile) ?? throw new PackValidationException(PackError.FileMissing, packId, f.Path,
                            $"art file '{f.ArtFile}' is not a team-art file of the pack");
                    else e.ArtData = template?.ArtData;
                    entries.Add(e);
                    byId.Add(id, e);
                }
            return new TeamRegistry(entries, superEntries);
        }

        // §3.5: every field the file leaves out is copied from the template; without one the skeleton is Japan 1's record (every
        // exposed field is then given by the file).
        private static TeamEntry Make(ClassicPrgRom rom, string id, string packId, TeamFile f, TeamEntry? template, List<SuperEntry> supers)
        {
            int classic = template?.ClassicIndex ?? Teams.Japan1;
            TeamRecord r = template?.Record.Clone() ?? TeamRecord.FromClassic(rom, Teams.EngineTeam(classic));
            if (f.CustomSkills != null) r.SetCustomSkills(f.CustomSkills);
            if (f.AiSet is { } ai) r.AiGroup = (byte)ai;
            if (f.ForceFormation1 is { } ff) r.ForceFormation1 = ff;
            if (f.ScriptPose is { } sp) r.ScriptPose = sp;
            if (f.KickoffFlag is { } kf) r.KickoffFlag = kf ? KickoffBit : (byte)0;
            if (f.CarrierAi is { } ca) { r.CarrierAi0 = (byte)ca[0]; r.CarrierAi1 = (byte)ca[1]; }
            if (f.Stadium is { } st) r.Stadium = (byte)st;
            if (f.Field is { } fi) r.FieldGroup = (byte)fi;
            if (f.Weather is { } we) r.WeatherRow = (byte)we;
            if (f.Music is { } mu) r.Music = (byte)mu;
            if (f.Palettes is { } pa) { r.Palette0 = (byte)pa[0]; r.Palette1 = (byte)pa[1]; }
            var players = (template?.PlayerNames ?? new IReadOnlyDictionary<string, string>?[TeamFile.Characters]).ToArray();
            if (f.Roster != null)
            {
                int first = Teams.FirstCharacter(classic);
                for (int i = 0; i < TeamFile.Characters; i++)
                {
                    CharacterFile c = f.Roster[i];
                    int row = first + i;
                    if (row >= r.RosterRows) r.SetRoster(row, 0, 0);
                    byte b0 = r.Roster(row, 0), b1 = r.Roster(row, 1), b2 = r.Roster(row, 2), b3 = r.Roster(row, 3);
                    if (c.Hp is { } hp) b0 = (byte)hp;
                    if (c.SpeedClass is { } sc) b1 = (byte)(b1 & ~0x03 | sc);
                    if (c.Contact is { } co) b2 = (byte)(b2 & ~0x03 | co);
                    if (c.AiClass is { } ac) b2 = (byte)(b2 & 0x3F | ac << 6);
                    if (c.Extra is { } ex) { b1 = (byte)(b1 & 0x03 | ex[0]); b2 = (byte)(b2 & 0xC3 | ex[1]); }
                    if (c.Skills is { } sk) b3 = (byte)sk;
                    r.SetRoster(row, 0, b0); r.SetRoster(row, 1, b1); r.SetRoster(row, 2, b2); r.SetRoster(row, 3, b3);
                    if (c.SuperRef != null)
                    {
                        SuperEntry s = supers.FirstOrDefault(x => x.StableId == c.SuperRef)
                            ?? throw new PackValidationException(PackError.UnknownSuper, packId, f.Path, $"super '{c.SuperRef}' is not loaded");
                        r.SetCustomSuper(row, s.Super, (byte)(c.SuperPower ?? r.SuperPower(row)));
                    }
                    else if (c.SuperId != null || r.CustomSuper(row) == null)
                        r.SetSuper(row, (byte)(c.SuperId ?? r.SuperId(row)), (byte)(c.SuperPower ?? r.SuperPower(row)));
                    else r.SetCustomSuper(row, r.CustomSuper(row), (byte)(c.SuperPower ?? r.SuperPower(row)));   // the template's custom super
                    if (c.Names != null) players[i] = c.Names;
                }
            }
            return new TeamEntry(id, packId, classic, r)
            {
                Names = f.Names ?? template?.Names ?? throw new PackValidationException(PackError.ManifestInvalid, packId, f.Path, "a team made from a classic template needs its own names"),
                PlayerNames = players,
                SeriesPoints = f.SeriesPoints ?? template?.SeriesPoints,
                ArtFile = f.ArtFile,
            };
        }

        /// <summary>The bit 00:BEF6 ORs into <c>$052D</c> (bit 6, the kickoff flag of §3.5).</summary>
        public const byte KickoffBit = 0x40;
    }
}
