using System;
using System.Collections.Generic;
using System.Globalization;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using FlowTeams = Kunio.Game.Core.Flow.Teams;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>One value of a team sheet: <see cref="Key"/> is the text id of its label (<c>editor.field.*</c>).</summary>
    public sealed record SheetField(string Key, string Value);

    /// <summary>A character of a team sheet: the record's roster row (research/notes/T358-LINEUP.md) and super.</summary>
    public sealed record SheetCharacter(int Number, string Name, int Hp, int SpeedClass, int Contact, int AiClass, int Skills,
        int Extra1, int Extra2, int SuperId, int SuperPower)
    {
        /// <summary>The locker room's letter A-D of the speed class.</summary>
        public char SpeedLetter => (char)('A' + SpeedClass);

        /// <summary>HP added in contacts (06:B03C: 20, 15, 12, 8).</summary>
        public int ContactStrength => TeamSheet.ContactStrengths[Contact];

        /// <summary>E27.g: the character's custom super (stable id), or null when <see cref="SuperId"/> names a classic super.</summary>
        public string? SuperRef { get; init; }
    }

    /// <summary>
    /// E7.k: what the team editor shows of a <see cref="TeamEntry"/> (docs/CONTENT_PACKS.md §3.5): names, behaviour, environment,
    /// palettes and the 6 characters. Engine-free; the editor draws it.
    /// </summary>
    public sealed class TeamSheet
    {
        public static readonly IReadOnlyList<int> ContactStrengths = new[] { 20, 15, 12, 8 };

        /// <summary>E7.q: the text key of a super's descriptive name (research/notes/SHOT_DATA.md §5).</summary>
        public static string SuperKey(int superId) => "editor.super." + superId.ToString("x2", System.Globalization.CultureInfo.InvariantCulture);

        private TeamSheet(TeamEntry e, string name, IReadOnlyList<SheetField> fields, IReadOnlyList<SheetCharacter> characters)
        {
            Entry = e; Name = name; Fields = fields; Characters = characters;
        }

        public TeamEntry Entry { get; }
        public string Name { get; }
        public IReadOnlyList<SheetField> Fields { get; }
        public IReadOnlyList<SheetCharacter> Characters { get; }

        public static TeamSheet Of(TeamEntry e, Strings text)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (text is null) throw new ArgumentNullException(nameof(text));
            TeamRecord r = e.Record;
            string yes = text["editor.yes"], no = text["editor.no"];
            string Hex(int v) => "$" + v.ToString("X2", CultureInfo.InvariantCulture);
            string Num(int v) => v.ToString(CultureInfo.InvariantCulture);
            var fields = new List<SheetField>
            {
                new("editor.field.id", e.StableId),
                new("editor.field.look", text[$"team.{e.ClassicIndex}"]),
                new("editor.field.ai_set", Num(r.AiGroup)),
                new("editor.field.formation1", r.ForceFormation1 ? yes : no),
                new("editor.field.script_pose", r.ScriptPose ? yes : no),
                new("editor.field.kickoff_flag", r.KickoffFlag != 0 ? yes : no),
                new("editor.field.carrier_ai", $"{Hex(r.CarrierAi0)} {Hex(r.CarrierAi1)}"),
                new("editor.field.stadium", Num(r.Stadium)),
                new("editor.field.field", Num(r.FieldGroup)),
                new("editor.field.weather", Num(r.WeatherRow)),
                new("editor.field.music", Hex(r.Music)),
                new("editor.field.palettes", $"{Hex(r.Palette0)} {Hex(r.Palette1)}"),
                new("editor.field.series_points", e.SeriesPoints is { } p ? Num(p) : text["editor.classic_value"]),
            };
            var characters = new List<SheetCharacter>();
            int first = FlowTeams.FirstCharacter(e.ClassicIndex);
            for (int i = 0; i < TeamFile.Characters; i++)
            {
                int row = first + i;
                int b1 = r.Roster(row, 1), b2 = r.Roster(row, 2);
                string name = e.PlayerNames[i] is { } own
                    ? (own.TryGetValue(text.Language, out string? n) ? n : own[Strings.Fallback])
                    : PlayerName(text, e.ClassicIndex, i);
                characters.Add(new SheetCharacter(FlowTeams.Number(e.ClassicIndex, i), name, r.Roster(row, 0), b1 & 3, b2 & 3, b2 >> 6,
                    r.Roster(row, 3), b1 & 0xFC, b2 & 0x3C, r.SuperId(row), r.SuperPower(row)) { SuperRef = r.CustomSuper(row)?.Key });
            }
            return new TeamSheet(e, e.Name(text), fields, characters);
        }

        // The pack's names (T358Names: player.<team>.<character>); without them the shirt number.
        private static string PlayerName(Strings text, int team, int character)
        {
            string id = T358NamesId(team, character);
            return text.Has(id) ? text[id] : "#" + FlowTeams.Number(team, character).ToString(CultureInfo.InvariantCulture);
        }

        private static string T358NamesId(int team, int character) => Packs.T358Names.Id(team, character);
    }
}
