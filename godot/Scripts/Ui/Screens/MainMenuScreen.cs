using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.b: the main menu after T358 (screenshot 0EiToiAia7): players of team 1 and team 2 (1-6 or CPU; CPU against CPU allowed), the mode
/// (Minibattle with +penalties and +overtime, PK tournament, PK training), player switch on SELECT, and the host (1P / 2P, with the series
/// score). Player 1 steers it; Start ends it with <see cref="ToConfig"/>. Every other setting of the config is kept from the one given.
/// </summary>
public sealed class MainMenuScreen : UiScreen
{
    public const int Cpu = 6;                                                   // value index of "CPU" in a team row

    private readonly MatchConfig _base;

    public MainMenuScreen(Strings text, MatchConfig? start = null, int[]? seriesWins = null) : base(text)
    {
        _base = start ?? new MatchConfig();
        SeriesWins = seriesWins ?? new[] { 0, 0 };
        Team1 = _base.Humans(0) == 0 ? Cpu : _base.Humans(0) - 1;
        Team2 = _base.Humans(1) == 0 ? Cpu : _base.Humans(1) - 1;
        Mode = (int)_base.Mode;
        Penalties = _base.Penalties;
        Overtime = _base.Overtime;
        Select = _base.SelectSwitch;
        Host = _base.HostTeam;
        Init();
    }

    public int[] SeriesWins { get; }
    public int Team1 { get; private set; }
    public int Team2 { get; private set; }
    public int Mode { get; private set; }
    public bool Penalties { get; private set; }
    public bool Overtime { get; private set; }
    public bool Select { get; private set; }
    public int Host { get; private set; }

    public UiOptionRow Team1Row { get; private set; } = null!;
    public UiOptionRow Team2Row { get; private set; } = null!;
    public UiOptionGrid ModeGrid { get; private set; } = null!;
    public UiToggle PenaltiesToggle { get; private set; } = null!;
    public UiToggle OvertimeToggle { get; private set; } = null!;
    public UiOptionRow SelectRow { get; private set; } = null!;
    public UiOptionGrid HostGrid { get; private set; } = null!;

    protected override void Build()
    {
        Strings t = Text;
        string[] counts = { "1", "2", "3", "4", "5", "6", t["menu.cpu"] };
        Elements.Add(new UiHeader(t["menu.players"]) { Y = 8 });
        Team1Row = new UiOptionRow(counts, Team1, t.Format("menu.team", 1)) { Y = 24, X = 16 };
        Team1Row.Changed += v => Team1 = v;
        Elements.Add(Team1Row);
        Team2Row = new UiOptionRow(counts, Team2, t.Format("menu.team", 2)) { Y = 36, X = 16 };
        Team2Row.Changed += v => Team2 = v;
        Elements.Add(Team2Row);

        Elements.Add(new UiHeader(t["menu.mode"]) { Y = 56 });
        ModeGrid = new UiOptionGrid(new[] { (t["menu.minibattle"], 16, 72), (t["menu.pk_tournament"], 128, 72), (t["menu.pk_training"], 128, 88) }, Mode) { Y = 72 };
        ModeGrid.Changed += v => { Mode = v; EnableToggles(); };
        Elements.Add(ModeGrid);
        PenaltiesToggle = new UiToggle(t["menu.penalties"], Penalties, 24) { Y = 84 };
        PenaltiesToggle.Changed += v => Penalties = v;
        Elements.Add(PenaltiesToggle);
        OvertimeToggle = new UiToggle(t["menu.overtime"], Overtime, 24) { Y = 96 };
        OvertimeToggle.Changed += v => Overtime = v;
        Elements.Add(OvertimeToggle);
        EnableToggles();

        Elements.Add(new UiHeader(t["menu.select"]) { Y = 116 });
        SelectRow = new UiOptionRow(new[] { t["menu.no"], t["menu.yes"] }, Select ? 1 : 0) { Y = 132 };
        SelectRow.Changed += v => Select = v == 1;
        Elements.Add(SelectRow);

        Elements.Add(new UiHeader(t["menu.host"]) { Y = 156 });
        string score = t.Format("menu.series", SeriesWins[0].ToString("00"), SeriesWins[1].ToString("00"));
        int middle = (UiCanvas.DefaultWidth - UiCanvas.Measure(score)) / 2;
        HostGrid = new UiOptionGrid(new[] { ("1P", middle - 32, 172), ("2P", middle + UiCanvas.Measure(score) + 16, 172) }, Host) { Y = 172 };
        HostGrid.Changed += v => Host = v;
        Elements.Add(HostGrid);
        Elements.Add(new UiLabel(score) { Y = 172 });
        Elements.Add(new UiLabel(t["menu.start"], UiColors.Other) { Y = 200 });
    }

    private void EnableToggles()
    {
        PenaltiesToggle.Enabled = OvertimeToggle.Enabled = Mode == (int)MatchMode.Minibattle;
    }

    /// <summary>The config of the menu: its rows over the config it started from (teams, lengths, weather... kept; line-ups kept when they fit
    /// the new numbers of players, else the default ones).</summary>
    public MatchConfig ToConfig()
    {
        MatchConfig c = _base;
        int h0 = Team1 == Cpu ? 0 : Team1 + 1, h1 = Team2 == Cpu ? 0 : Team2 + 1;
        TeamLineup? l0 = Humans(c.Lineup(0)) == h0 ? c.Lineup(0) : null, l1 = Humans(c.Lineup(1)) == h1 ? c.Lineup(1) : null;
        MatchConfig Make(TeamLineup? a, TeamLineup? b) => new(h0, h1, (MatchMode)Mode, Overtime, c.OvertimeSeconds, Penalties, Host, Select,
            c.HalfSeconds, c.BotSpeed, c.Humidity, c.Rain, c.Wind, c.Surface, c.Lightning, c.Tornado, c.Team(0), c.Team(1), c.Autoban, c.AutobanCount,
            c.CaptainMayMoveHumans, c.AllowSameTeam, c.ViewRule, a, b);
        try { return Make(l0, l1); }
        catch (System.ArgumentException) { return Make(null, null); }          // a kept line-up that does not fit: the default ones
    }

    private static int Humans(TeamLineup lineup)
    {
        int n = 0;
        foreach (byte controller in lineup.Controllers) if (controller != TeamLineup.Ai) n++;
        return n;
    }
}
