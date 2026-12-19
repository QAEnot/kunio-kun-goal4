using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>One character of a <see cref="TeamDraft"/>: every §3.5 field, editable.</summary>
    public sealed class CharacterDraft
    {
        public string NameRu { get; set; } = "";
        public string NameEn { get; set; } = "";
        public int Hp { get; set; }
        public int SpeedClass { get; set; }
        public int Contact { get; set; }
        public int AiClass { get; set; }
        public int Skills { get; set; }
        public int Extra1 { get; set; }
        public int Extra2 { get; set; }
        public int SuperId { get; set; }
        public int SuperPower { get; set; }

        /// <summary>E27.g: a custom super's stable id (§3.6); null: <see cref="SuperId"/>.</summary>
        public string? SuperRef { get; set; }
    }

    /// <summary>
    /// E7.l: a team as the editor changes it: every field of a team file (docs/CONTENT_PACKS.md §3.5) with its value, names in both
    /// languages. <see cref="Template"/> is the classic team whose art the team shows (the root of its template chain); since every
    /// gameplay field is written, the template gives only what the file has no field for. <see cref="ToJson"/> is checked by
    /// <see cref="TeamFile.Parse"/>, so a draft that saves is a team file that loads.
    /// </summary>
    public sealed class TeamDraft
    {
        public string Id { get; set; } = "";
        public string Template { get; set; } = "";
        public string NameRu { get; set; } = "";
        public string NameEn { get; set; } = "";
        public int AiSet { get; set; }
        public bool ForceFormation1 { get; set; }
        public bool ScriptPose { get; set; }
        public bool KickoffFlag { get; set; }
        public int CarrierAi0 { get; set; }
        public int CarrierAi1 { get; set; }
        public int Stadium { get; set; }
        public int Field { get; set; }
        public int Weather { get; set; }
        public int Music { get; set; }

        /// <summary>Points for beating the team in the series; null: the template's (a classic team's 05:B46C value).</summary>
        public int? SeriesPoints { get; set; }

        /// <summary>The team sheet's path in its own pack (§3.7, E7.g); kept when a mod team is saved back.</summary>
        public string? ArtFile { get; set; }
        public List<SkillDraft> CustomSkills { get; } = new();

        public int Palette0 { get; set; }
        public int Palette1 { get; set; }
        public IReadOnlyList<CharacterDraft> Characters { get; } = Enumerable.Range(0, TeamFile.Characters).Select(_ => new CharacterDraft()).ToArray();

        /// <summary>The draft of registry team <paramref name="e"/>; <paramref name="text"/> gives a classic team's names (any language
        /// of it, both are read). <paramref name="basePackId"/> names the classic teams (<c>classic</c>).</summary>
        public static TeamDraft Of(TeamEntry e, Strings text, string basePackId)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (text is null) throw new ArgumentNullException(nameof(text));
            TeamRecord r = e.Record;
            Strings ru = text.WithLanguage("ru"), en = text.WithLanguage("en");
            var d = new TeamDraft
            {
                Id = e.StableId.Substring(e.StableId.IndexOf('/') + 1),
                Template = $"{basePackId}/{TeamRegistry.ClassicNames[e.ClassicIndex]}",
                NameRu = Fit(e.Names?["ru"] ?? ru[$"team.{e.ClassicIndex}"], TeamFile.MaxTeamName),
                NameEn = Fit(e.Names?["en"] ?? en[$"team.{e.ClassicIndex}"], TeamFile.MaxTeamName),
                AiSet = r.AiGroup,
                ForceFormation1 = r.ForceFormation1,
                ScriptPose = r.ScriptPose,
                KickoffFlag = r.KickoffFlag != 0,
                CarrierAi0 = r.CarrierAi0,
                CarrierAi1 = r.CarrierAi1,
                Stadium = r.Stadium,
                Field = r.FieldGroup,
                Weather = r.WeatherRow,
                Music = r.Music,
                SeriesPoints = e.SeriesPoints,
                Palette0 = r.Palette0,
                Palette1 = r.Palette1,
                ArtFile = e.IsClassic ? null : e.ArtFile,
            };
            d.CustomSkills.AddRange(r.CustomSkills.Select(SkillDraft.Of));
            TeamSheet sheetRu = TeamSheet.Of(e, ru), sheetEn = TeamSheet.Of(e, en);
            for (int i = 0; i < TeamFile.Characters; i++)
            {
                SheetCharacter s = sheetEn.Characters[i];
                CharacterDraft c = d.Characters[i];
                c.NameRu = Fit(sheetRu.Characters[i].Name, TeamFile.MaxPlayerName);
                c.NameEn = Fit(s.Name, TeamFile.MaxPlayerName);
                c.Hp = s.Hp; c.SpeedClass = s.SpeedClass; c.Contact = s.Contact; c.AiClass = s.AiClass; c.Skills = s.Skills;
                c.Extra1 = s.Extra1; c.Extra2 = s.Extra2; c.SuperId = s.SuperId; c.SuperPower = s.SuperPower; c.SuperRef = s.SuperRef;
            }
            return d;
        }

        /// <summary>A new team made from <paramref name="e"/>: its draft under a new id and names.</summary>
        public static TeamDraft NewFrom(TeamEntry e, Strings text, string basePackId, string id, string nameRu, string nameEn)
        {
            TeamDraft d = Of(e, text, basePackId);
            d.Id = id; d.ArtFile = null; d.NameRu = Fit(nameRu, TeamFile.MaxTeamName); d.NameEn = Fit(nameEn, TeamFile.MaxTeamName);
            return d;
        }

        /// <summary>The team file (§3.5), UTF-8 JSON with every field; throws <see cref="Packs.PackValidationException"/> when a value
        /// is out of its range (the same check as loading).</summary>
        public byte[] ToJson(string? packId = null)
        {
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                w.WriteStartObject();
                w.WriteString("id", Id);
                w.WriteString("template", Template);
                Names(w, NameRu, NameEn);
                w.WriteStartObject("behaviour");
                w.WriteNumber("aiSet", AiSet);
                w.WriteBoolean("forceFormation1", ForceFormation1);
                w.WriteBoolean("scriptPose", ScriptPose);
                w.WriteBoolean("kickoffFlag", KickoffFlag);
                Bytes(w, "carrierAi", CarrierAi0, CarrierAi1);
                w.WriteEndObject();
                w.WriteStartObject("environment");
                w.WriteNumber("stadium", Stadium);
                w.WriteNumber("field", Field);
                w.WriteNumber("weather", Weather);
                w.WriteNumber("music", Music);
                w.WriteEndObject();
                if (SeriesPoints is { } p) { w.WriteStartObject("series"); w.WriteNumber("points", p); w.WriteEndObject(); }
                Bytes(w, "palettes", Palette0, Palette1);
                w.WriteStartArray("characters");
                foreach (CharacterDraft c in Characters)
                {
                    w.WriteStartObject();
                    Names(w, c.NameRu, c.NameEn);
                    w.WriteNumber("hp", c.Hp);
                    w.WriteNumber("speedClass", c.SpeedClass);
                    w.WriteNumber("contact", c.Contact);
                    w.WriteNumber("aiClass", c.AiClass);
                    w.WriteNumber("skills", c.Skills);
                    if ((c.Extra1 | c.Extra2) != 0) Bytes(w, "extra", c.Extra1, c.Extra2);
                    w.WriteStartObject("super");
                    if (c.SuperRef != null) w.WriteString("ref", c.SuperRef);
                    else w.WriteString("id", "0x" + c.SuperId.ToString("X2", CultureInfo.InvariantCulture));
                    w.WriteNumber("power", c.SuperPower);
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                if (CustomSkills.Count > 0)
                {
                    w.WritePropertyName("customSkills");
                    JsonSerializer.Serialize(w, CustomSkills, SkillDraft.Json);
                }
                if (ArtFile != null) { w.WriteStartObject("art"); w.WriteString("file", ArtFile); w.WriteEndObject(); }
                w.WriteEndObject();
            }
            byte[] json = stream.ToArray();
            TeamFile.Parse(json, packId, Path);
            return json;
        }

        /// <summary>The file's path in its mod: <c>teams/&lt;id&gt;.team.json</c>.</summary>
        public string Path => $"teams/{Id}.team.json";

        private static void Names(Utf8JsonWriter w, string ru, string en)
        {
            w.WriteStartObject("names");
            w.WriteString("ru", ru);
            w.WriteString("en", en);
            w.WriteEndObject();
        }

        private static void Bytes(Utf8JsonWriter w, string name, int a, int b)
        {
            w.WriteStartArray(name);
            w.WriteNumberValue(a);
            w.WriteNumberValue(b);
            w.WriteEndArray();
        }

        private static string Fit(string s, int max) => s.Length <= max ? s : s.Substring(0, max);
    }
}
