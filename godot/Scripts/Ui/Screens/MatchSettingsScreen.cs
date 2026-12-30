using System;
using System.Linq;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.d: match settings after T358 (mUqfcNAjMt): half time 1 / 2 / 3 / 4 min (E22.k) or a value of one's own (1-10 min), bot speed
/// shared or per team in CPU duels, the field's start humidity 0-100 % in steps of 20. The host captain steers. Start gives <see cref="ToConfig"/>, B goes back.
/// The own value: A on it starts editing (a dotted line under the digits while editing, E22.q), left/right change the minutes; A ends and moves on, B ends.
/// B goes to the previous row; on the first one (and not editing) back to team select.
/// </summary>
public sealed class MatchSettingsScreen : UiScreen
{
    public static readonly int[] Fixed = { 1, 2, 3, 4 };   // E22.k: 1 min added; 2 stays the default (MatchConfig)
    public const int MinMinutes = MatchConfig.MinHalfSeconds / 60, MaxMinutes = MatchConfig.MaxHalfSeconds / 60;

    private readonly MatchConfig _base;

    private readonly StadiumFile[] _designs;
    private int _stadium;
    public StadiumFile? SelectedStadium => _stadium == 0 ? null : _designs[_stadium - 1];

    public MatchSettingsScreen(Strings text, MatchConfig config, StadiumFile[]? designs = null, StadiumFile? selected = null) : base(text)
    {
        _designs = designs ?? Array.Empty<StadiumFile>();
        _stadium = 1 + Array.FindIndex(_designs, d => d.Id == selected?.Id);
        _base = config ?? throw new ArgumentNullException(nameof(config));
        Owners = 1 << Kunio.Client.Input.LocalHumans.SettingsPad(config);
        int minutes = Math.Clamp(config.HalfSeconds / 60, MinMinutes, MaxMinutes);
        HalfChoice = Array.IndexOf(Fixed, minutes) is int i && i >= 0 ? i : Fixed.Length;
        Custom = HalfChoice == Fixed.Length ? minutes : 5;
        BotSpeed = BotLevelMenu.Index(config.BotSpeed);
        _botSpeed1 = BotLevelMenu.Index(config.BotSpeed1);
        Humidity = config.Humidity / 20;
        Init();
    }

    /// <summary>0-3: the fixed lengths (E22.k), 4: <see cref="Custom"/>.</summary>
    public int HalfChoice { get; private set; }
    public int Custom { get; private set; }
    public int BotSpeed { get; private set; }
    private int _botSpeed1;
    public int Humidity { get; private set; }

    public int Minutes => HalfChoice < Fixed.Length ? Fixed[HalfChoice] : Custom;

    public HalfTimeRow HalfRow { get; private set; } = null!;
    public UiOptionRow? BotRow { get; private set; }
    public UiValueRow? Team1Bots { get; private set; }
    public UiValueRow? Team2Bots { get; private set; }
    public UiOptionRow HumidityRow { get; private set; } = null!;

    /// <summary>B pressed on the first row, nothing being edited.</summary>
    public event Action? GoBack;

    /// <summary>E18.i: T358's centring on 02/86: the left edge on the tile column left of the exact centre.</summary>
    public static int TileCentre(int width) => (UiCanvas.DefaultWidth - width) / 2 & ~7;

    public static int TileCentre(string text) => TileCentre(UiCanvas.Measure(text));

    /// <summary>E18.i: the gap between the minutes (two tiles on 02/86).</summary>
    public const int MinutesGap = 16;

    protected override void Build()
    {
        Strings t = Text;
        if (_base.Mode == MatchMode.Minibattle)
            Elements.Add(new UiLabel(t.Format("menu.left_team", _base.HostTeam + 1), UiColors.Tab) { Y = 4 });
        Elements.Add(new UiHeader(t["match.half_time"]) { Y = 24, X = TileCentre(UiHeader.Ball + " " + t["match.half_time"]) });
        HalfRow = new HalfTimeRow(this) { Y = 48 };
        Elements.Add(HalfRow);
        Elements.Add(new UiHeader(t["match.bot_speed"]) { Y = _base.CpuDuel ? 80 : 88, X = TileCentre(UiHeader.Ball + " " + t["match.bot_speed"]) });
        if (_base.CpuDuel)
        {
            Team1Bots = TeamRow(0, BotSpeed);
            Team2Bots = TeamRow(1, _botSpeed1);
            Team1Bots.Changed += v => BotSpeed = v;
            Team2Bots.Changed += v => _botSpeed1 = v;
            Elements.Add(Team1Bots);
            Elements.Add(Team2Bots);
        }
        else
        {
            BotRow = BotLevelMenu.Row(t, BotSpeed);
            BotRow.Changed += v => BotSpeed = v;
            Elements.Add(BotRow);
        }
        Elements.Add(new UiHeader(t["match.humidity"]) { Y = 152, X = TileCentre(UiHeader.Ball + " " + t["match.humidity"]) });
        HumidityRow = new UiOptionRow(Enumerable.Range(0, 6).Select(i => t.Format("match.percent", i * 20)), Humidity) { Y = 176 };
        HumidityRow.X = TileCentre(HumidityRow.Width + 8) + 8;                 // E18.i: the hack's row " 0% 20% …" starts with a space
        HumidityRow.Changed += v => Humidity = v;
        Elements.Add(HumidityRow);
        if (_designs.Length > 0)
        {
            bool ru = t.Language == "ru";
            var names = _designs.Select(d => d.Name.Length <= 18 ? d.Name : d.Name[..16] + "..")
                .Prepend(ru ? "Стандартный" : "Standard");
            var row = new UiValueRow(ru ? "Стадион" : "Stadium", names, _stadium) { Y = 204, ValueX = 96 };
            row.Changed += i => _stadium = i;
            Elements.Add(row);
        }
    }

    private UiValueRow TeamRow(int team, int level)
    {
        // Use team-select numbering even if the host puts team 2 on the left.
        string name = TeamChoice.Name(Text, _base, team);
        if (name.Length > 10) name = name[..8] + "..";
        // Leave one tile between the pad's numbered cursor and the CPU label.
        return new UiValueRow($" {Text["menu.cpu"]}{team + 1}  {name}", BotLevelMenu.Names(Text), level)
            { LabelX = 16, ValueX = 168, Y = 104 + 24 * team };
    }

    protected override void OnBack(int pad) => GoBack?.Invoke();

    public MatchConfig ToConfig()
    {
        var weather = SelectedStadium?.Weather;
        return MatchConfigs.With(_base, halfSeconds: Minutes * 60, botSpeed: BotLevelMenu.Level(BotSpeed),
            humidity: Humidity * 20, surface: weather?.Surface, rain: weather?.Rain, wind: weather?.Wind,
            lightning: weather?.Lightning, tornado: weather?.Tornado, botSpeed1: _base.CpuDuel ? BotLevelMenu.Level(_botSpeed1) : null);
    }

    /// <summary>The half time row: three fixed values and the own one, which A edits.</summary>
    public sealed class HalfTimeRow : UiElement
    {
        private readonly MatchSettingsScreen _s;
        public HalfTimeRow(MatchSettingsScreen s) => _s = s;

        public bool Editing { get; set; }

        public override bool Focusable => true;

        /// <summary>E22.o: the player changed the half time on this screen.</summary>
        public bool Picked { get; set; }
        public override void Pick() => Picked = true;

        public override bool Step(int delta)
        {
            if (Editing)
            {
                int m = MinMinutes + Cycle(_s.Custom - MinMinutes, delta, MaxMinutes - MinMinutes + 1);
                if (m == _s.Custom) return false;
                _s.Custom = m;
                Picked = true;
                return true;
            }
            int c = Cycle(_s.HalfChoice, delta, Fixed.Length + 1);
            if (c == _s.HalfChoice) return false;
            _s.HalfChoice = c;
            Picked = true;
            return true;
        }

        // A on the own value starts the editor; A in the editor ends it and lets the focus move on.
        public override bool Activate()
        {
            if (Editing) { Editing = false; return false; }
            if (_s.HalfChoice != Fixed.Length) return false;
            Editing = true;
            return true;
        }

        public override bool Cancel()
        {
            if (!Editing) return false;
            Editing = false;
            return true;
        }

        private static int RowWidth(string[] values, int gap) => values.Sum(UiCanvas.Measure) + gap * (values.Length - 1);

        /// <summary>E22.q: T358's 16-px gap when the row and the cursor's tile fit the screen, otherwise one tile.</summary>
        public static int RowGap(string[] values)
        {
            int x = TileCentre(RowWidth(values, MinutesGap));
            return x >= 8 && x + RowWidth(values, MinutesGap) <= UiCanvas.DefaultWidth ? MinutesGap : 8;
        }

        /// <summary>E22.q: the row's left edge (the cursor's tile included) and right edge, for the smoke.</summary>
        public (int Left, int Right) Bounds()
        {
            string[] values = Values();
            int gap = RowGap(values), width = RowWidth(values, gap), x = TileCentre(width);
            return (x - 8, x + width);
        }

        private string[] Values() => Fixed.Select(m => _s.Text.Format("match.minutes", m)).Append(_s.Text.Format("match.minutes", _s.Custom)).ToArray();

        public override void Draw(UiCanvas canvas, bool focused)
        {
            string[] values = Values();
            int gap = RowGap(values), x = TileCentre(RowWidth(values, gap));
            for (int i = 0; i < values.Length; i++)
            {
                int w = UiCanvas.Measure(values[i]);
                bool own = i == values.Length - 1;
                int choice = i;
                _s.Hit(x - 3, Y - 2, w + 6, 12, (click, _) =>
                {
                    _s.Focus = _s.Elements.IndexOf(this);
                    if (!click) return;
                    if (own && Editing) Step(1);
                    else { _s.HalfChoice = choice; Editing = own; Picked = true; }
                    _s.PlaySound(ChooseSound);
                });
                canvas.Text(x, Y, values[i], UiColors.Choice(i == _s.HalfChoice, Picked, bright: false));
                if (i == _s.HalfChoice && Picked) canvas.PickedMark(x, Y, values[i]);          // E22.o
                if (i == _s.HalfChoice && focused)
                {
                    canvas.Marker(x - 8, Y);                                                  // E18.f: T358's cursor
                }
                // E18.i: T358 underlines the own value's digits with white dots 11 lines down (02/86); E22.q: only while editing.
                if (own && Editing)
                    canvas.Dots(x + 1, x + UiCanvas.Measure(_s.Custom.ToString()), Y + 11, UiColors.Text);
                x += w + gap;
            }
        }
    }
}

// Menu indices are independent of saved and network IDs (Prime = 3, R5 = 4).
internal static class BotLevelMenu
{
    private static readonly BotSpeed[] Order =
        [BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard, BotSpeed.R5, BotSpeed.Prime];

    internal static int Index(BotSpeed level) => Array.IndexOf(Order, level);
    internal static BotSpeed Level(int index) => Order[index];
    internal static string Name(Strings text, BotSpeed level) => text[$"match.bot.{level.ToString().ToLowerInvariant()}"];
    internal static string[] Names(Strings text) => Order.Select(level => Name(text, level)).ToArray();

    // A per-position override adds the "use default" option at index and code zero.
    internal static int OverrideIndex(byte code) => code == 0 ? 0 : Index((BotSpeed)(code - 1)) + 1;
    internal static byte OverrideCode(int index) => index == 0 ? (byte)0 : (byte)((int)Level(index - 1) + 1);

    internal static UiOptionRow Row(Strings text, int index)
    {
        var row = new UiOptionRow(Names(text), index) { Y = 112 };
        // A full-width row leaves no cell for a marker on the left.
        row.MarkerAbove = row.Width + 8 > UiCanvas.DefaultWidth;
        int inset = row.MarkerAbove ? 0 : 8;
        row.X = MatchSettingsScreen.TileCentre(row.Width + inset) + inset;
        return row;
    }
}
