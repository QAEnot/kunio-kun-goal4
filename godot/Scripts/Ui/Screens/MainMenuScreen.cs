using System.Linq;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.b: the main menu after T358 (screenshot 0EiToiAia7): players of team 1 and team 2 (1-6 or CPU; CPU against CPU allowed), the mode
/// (Minibattle with +penalties and +overtime, PK tournament, PK training), player switch on SELECT, and a host rotation interval (with the series
/// score). Player 1 steers it; Start ends it with <see cref="ToConfig"/>. Every other setting of the config is kept from the one given.
/// </summary>
public sealed class MainMenuScreen : UiScreen
{
    public const int DefaultTarget = MatchConfig.DefaultWinTarget;
    public const int Cpu = 6;                                                   // value index of "CPU" in a team row

    private readonly MatchConfig _base;
    private readonly int _games;
    private int _penaltyHost;

    public MainMenuScreen(Strings text, MatchConfig? start = null, int[]? seriesWins = null, int? winTarget = null,
        int games = 0, int hostInterval = Series.DefaultHostInterval) : base(text)
    {
        _base = start ?? new MatchConfig(allowSameTeam: true);
        SeriesWins = seriesWins ?? new[] { 0, 0 };
        WinTarget = winTarget ?? _base.WinTarget;
        Team1 = _base.Humans(0) == 0 ? Cpu : _base.Humans(0) - 1;
        Team2 = _base.Humans(1) == 0 ? Cpu : _base.Humans(1) - 1;
        Mode = (int)_base.Mode;
        Penalties = _base.Penalties;
        Overtime = _base.Overtime;
        Select = _base.SelectSwitch;
        _games = games;
        HostInterval = hostInterval;
        _penaltyHost = _base.Mode == MatchMode.Minibattle ? 0 : _base.HostTeam;
        Init();
    }

    public int WinTarget { get; private set; }
    public UiValueRow TargetRow { get; private set; } = null!;
    public int[] SeriesWins { get; }
    public int Team1 { get; private set; }
    public int Team2 { get; private set; }
    public int Mode { get; private set; }
    public bool Penalties { get; private set; }
    public bool Overtime { get; private set; }
    public bool Select { get; private set; }
    public int HostInterval { get; private set; }
    public int Host => Mode == (int)MatchMode.Minibattle ? Series.HostForNextGame(_games, HostInterval) : _penaltyHost;

    public UiOptionGrid Team1Row { get; private set; } = null!;
    public UiOptionGrid Team2Row { get; private set; } = null!;
    public UiOptionGrid ModeGrid { get; private set; } = null!;
    public UiToggle PenaltiesToggle { get; private set; } = null!;
    public UiToggle OvertimeToggle { get; private set; } = null!;
    public UiOptionGrid SelectRow { get; private set; } = null!;
    public UiValueRow HostRow { get; private set; } = null!;

    private static string[] HostIntervals(Strings text) =>
        [text["menu.host_off"], .. Enumerable.Range(1, Series.MaxHostInterval).Select(n => n.ToString())];

    // E18.g: T358's 02/81 by tile (the capture menus-03-0281-next): client y = 8 × row - 8, x = 8 × column. Every value is white; the
    // marker shows the choice of the row with the focus.
    protected override void Build()
    {
        Strings t = Text;
        string[] counts = { "1", "2", "3", "4", "5", "6", t["menu.cpu"] };
        int[] countX = { 104, 120, 136, 152, 168, 184, 208 };
        Elements.Add(new UiHeader(t["menu.players"]) { Y = 8, X = 48 });
        Elements.Add(new UiLabel(t.Format("menu.team", 1)) { Y = 24, X = 24 });
        Team1Row = new UiOptionGrid(counts.Select((c, i) => (c, countX[i], 24)), Team1) { Y = 24 };
        Team1Row.Changed += v => Team1 = v;
        Elements.Add(Team1Row);
        Elements.Add(new UiLabel(t.Format("menu.team", 2)) { Y = 40, X = 24 });
        Team2Row = new UiOptionGrid(counts.Select((c, i) => (c, countX[i], 40)), Team2) { Y = 40 };
        Team2Row.Changed += v => Team2 = v;
        Elements.Add(Team2Row);

        Elements.Add(new UiHeader(t["menu.mode"]) { Y = 64, X = 80 });
        ModeGrid = new UiOptionGrid(new[] { (t["menu.minibattle"], 32, 80), (t["menu.pk_tournament"], 136, 80), (t["menu.pk_training"], 136, 96) }, Mode)
            { Y = 80 };
        ModeGrid.Changed += v => { Mode = v; Init(); };
        Elements.Add(ModeGrid);
        PenaltiesToggle = new UiToggle(t["menu.penalties"], Penalties, 40) { Y = 88 };
        PenaltiesToggle.Changed += v => Penalties = v;
        Elements.Add(PenaltiesToggle);
        OvertimeToggle = new UiToggle(t["menu.overtime"], Overtime, 40) { Y = 96 };
        OvertimeToggle.Changed += v => Overtime = v;
        Elements.Add(OvertimeToggle);

        Elements.Add(new UiHeader(t["menu.select"]) { Y = 120, X = 24 });
        SelectRow = new UiOptionGrid(new[] { (t["menu.no"], 56, 136), (t["menu.yes"], 184, 136) }, Select ? 1 : 0) { Y = 136 };
        SelectRow.Changed += v => Select = v == 1;
        Elements.Add(SelectRow);
        Elements.Add(new Mascot { Y = 136 });

        bool series = Mode == (int)MatchMode.Minibattle;
        if (series) Elements.Add(new UiHeader(t["menu.auto_host"]) { Y = 168 });
        HostRow = series
            ? new UiValueRow(t["menu.host_games"], HostIntervals(t), HostInterval)
            : new UiValueRow(t["menu.host"], ["1P", "2P"], Host);
        HostRow.LabelX = 40;
        HostRow.ValueX = 192;
        HostRow.Y = 182;
        Elements.Add(HostRow);
        string score = t.Format("menu.series", SeriesWins[0].ToString("00"), SeriesWins[1].ToString("00"));
        string Status() => t.Format("menu.left_team", Host + 1) + (series ? "  " + score : "");
        var status = new UiLabel(Status(), UiColors.Tab) { Y = 196 };
        Elements.Add(status);
        HostRow.Changed += v =>
        {
            if (series) HostInterval = v;
            else _penaltyHost = v;
            status.Text = Status();
        };

        // Going back to setup keeps the running series. Its new target must still be reachable.
        int first = System.Math.Min(Series.MaxWins, SeriesWins.Max() + 1);
        WinTarget = System.Math.Clamp(WinTarget, first, Series.MaxWins);
        TargetRow = new UiValueRow(t["menu.win_target"], Enumerable.Range(first, Series.MaxWins - first + 1).Select(n => n.ToString()), WinTarget - first)
            { Y = 210, LabelX = 40, ValueX = 192 };
        TargetRow.Changed += index => WinTarget = index + first;
        Elements.Add(TargetRow);
        EnableToggles();
    }

    private void EnableToggles()
    {
        TargetRow.Enabled = PenaltiesToggle.Enabled = OvertimeToggle.Enabled = Mode == (int)MatchMode.Minibattle;
    }

    /// <summary>The config of the menu: its rows over the config it started from (teams, lengths, weather... kept; line-ups kept when they fit
    /// the new numbers of players, else the default ones).</summary>
    public MatchConfig ToConfig() => MatchConfigs.With(_base, humans0: Team1 == Cpu ? 0 : Team1 + 1, humans1: Team2 == Cpu ? 0 : Team2 + 1,
        mode: (MatchMode)Mode, overtime: Overtime, penalties: Penalties, hostTeam: Host, selectSwitch: Select, winTarget: WinTarget);

    /// <summary>E18.g: the boy with the ball between "Нет" and "Да": T358's object 0 (type 0, frame 0, team 0, character 0, kit $00) at
    /// (128, 172) and the ball, object 12 (type 1, frame 0), at (140, 173) ($78A0 / $7900), on top of him (lower OAM). Object y - 7 is the
    /// client's y (the marker: object y 39, row y 32).</summary>
    private sealed class Mascot : UiElement
    {
        public override void Draw(UiCanvas canvas, bool focused)
        {
            canvas.Objects.Add(new UiObject(T358SpriteImage.BallType, 0, 140, 173 - 7));
            canvas.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0, 128, 172 - 7, Kit: T358SpriteImage.MenuKits[0]));
        }
    }
}
