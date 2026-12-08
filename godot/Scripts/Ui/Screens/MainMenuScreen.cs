using System.Linq;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;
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

    public UiOptionGrid Team1Row { get; private set; } = null!;
    public UiOptionGrid Team2Row { get; private set; } = null!;
    public UiOptionGrid ModeGrid { get; private set; } = null!;
    public UiToggle PenaltiesToggle { get; private set; } = null!;
    public UiToggle OvertimeToggle { get; private set; } = null!;
    public UiOptionGrid SelectRow { get; private set; } = null!;
    public UiOptionGrid HostGrid { get; private set; } = null!;

    // E18.g: T358's 02/81 by tile (the capture menus-03-0281-next): client y = 8 × row - 8, x = 8 × column. Every value is white; the
    // marker shows the choice of the row with the focus.
    protected override void Build()
    {
        Strings t = Text;
        string[] counts = { "1", "2", "3", "4", "5", "6", t["menu.cpu"] };
        int[] countX = { 104, 120, 136, 152, 168, 184, 208 };
        Elements.Add(new UiHeader(t["menu.players"]) { Y = 8, X = 48 });
        Elements.Add(new UiLabel(t.Format("menu.team", 1)) { Y = 24, X = 24 });
        Team1Row = new UiOptionGrid(counts.Select((c, i) => (c, countX[i], 24)), Team1) { Y = 24, Bright = true };
        Team1Row.Changed += v => Team1 = v;
        Elements.Add(Team1Row);
        Elements.Add(new UiLabel(t.Format("menu.team", 2)) { Y = 40, X = 24 });
        Team2Row = new UiOptionGrid(counts.Select((c, i) => (c, countX[i], 40)), Team2) { Y = 40, Bright = true };
        Team2Row.Changed += v => Team2 = v;
        Elements.Add(Team2Row);

        Elements.Add(new UiHeader(t["menu.mode"]) { Y = 64, X = 80 });
        ModeGrid = new UiOptionGrid(new[] { (t["menu.minibattle"], 32, 80), (t["menu.pk_tournament"], 136, 80), (t["menu.pk_training"], 136, 96) }, Mode)
            { Y = 80, Bright = true };
        ModeGrid.Changed += v => { Mode = v; EnableToggles(); };
        Elements.Add(ModeGrid);
        PenaltiesToggle = new UiToggle(t["menu.penalties"], Penalties, 40) { Y = 88 };
        PenaltiesToggle.Changed += v => Penalties = v;
        Elements.Add(PenaltiesToggle);
        OvertimeToggle = new UiToggle(t["menu.overtime"], Overtime, 40) { Y = 96 };
        OvertimeToggle.Changed += v => Overtime = v;
        Elements.Add(OvertimeToggle);
        EnableToggles();

        Elements.Add(new UiHeader(t["menu.select"]) { Y = 120, X = 24 });
        SelectRow = new UiOptionGrid(new[] { (t["menu.no"], 56, 136), (t["menu.yes"], 184, 136) }, Select ? 1 : 0) { Y = 136, Bright = true };
        SelectRow.Changed += v => Select = v == 1;
        Elements.Add(SelectRow);
        Elements.Add(new Mascot { Y = 136 });

        Elements.Add(new UiHeader(t["menu.host"]) { Y = 168, X = 72 });
        string score = t.Format("menu.series", SeriesWins[0].ToString("00"), SeriesWins[1].ToString("00"));
        HostGrid = new UiOptionGrid(new[] { ("1P", 80, 184), ("2P", 168, 184) }, Host) { Y = 184, Bright = true };
        HostGrid.Changed += v => Host = v;
        Elements.Add(HostGrid);
        Elements.Add(new UiLabel(score) { Y = 184, X = 104 });
        Elements.Add(new VersionBox(t["menu.version"]) { Y = 200 });
    }

    private void EnableToggles()
    {
        PenaltiesToggle.Enabled = OvertimeToggle.Enabled = Mode == (int)MatchMode.Minibattle;
    }

    /// <summary>The config of the menu: its rows over the config it started from (teams, lengths, weather... kept; line-ups kept when they fit
    /// the new numbers of players, else the default ones).</summary>
    public MatchConfig ToConfig() => MatchConfigs.With(_base, humans0: Team1 == Cpu ? 0 : Team1 + 1, humans1: Team2 == Cpu ? 0 : Team2 + 1,
        mode: (MatchMode)Mode, overtime: Overtime, penalties: Penalties, hostTeam: Host, selectSwitch: Select);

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

    /// <summary>E18.g: the framed box at the bottom (tiles rows 26-28, columns 5-27): a black line, a white band of 2 px, a black line, the
    /// text centred on a tile.</summary>
    private sealed class VersionBox : UiElement
    {
        private const int Left = 40, Width = 184, Height = 24, Black = 0x0F;
        private readonly string _text;
        public VersionBox(string text) => _text = text;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            canvas.Fill(Left, Y, Width, Height, Black);
            canvas.Fill(Left + 1, Y + 1, Width - 2, Height - 2, UiColors.Text);
            canvas.Fill(Left + 3, Y + 3, Width - 6, Height - 6, Black);
            canvas.Fill(Left + 4, Y + 4, Width - 8, Height - 8, UiColors.Background);
            canvas.Text((Left + (Width - UiCanvas.Measure(_text)) / 2) & ~7, Y + 8, _text, UiColors.Text);
        }
    }
}
