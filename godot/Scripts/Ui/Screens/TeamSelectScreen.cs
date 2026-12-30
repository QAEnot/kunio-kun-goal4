using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.c: team select after T358 (fZknLew5Uy, Nu6Io5fpAs): the mode and "n на n", the autoban question at the start of a series, the tabs
/// Команды / Статистика, one scrolling list of national teams a side (five shown, the cursor in the middle), the series score.
/// <list type="bullet">
/// <item>Team 1's list follows its captain (pad 0), team 2's its captain (pad 1); a CPU side is chosen by player 1 after their own.</item>
/// <item>All rules are <see cref="Series"/>'s: banned teams are not in the lists; used teams are red but can be picked; the same team twice only
/// when the series allows it.</item>
/// <item>A picks, B takes the pick back (B with nothing picked by player 1: back to the menu). With both picked, A or Start of player 1
/// raises <see cref="Done"/>.</item>
/// </list>
/// SELECT before a local Minibattle pick opens a draft of the scores and used marks.
/// <para>E20.i (developer, 2026-12-09): with <see cref="TeamKits"/> a human side's A on a team moves its cursor to its field player
/// (<see cref="KitStage.Field"/>): Left/Right change the shirt, Up/Down the shorts, live on the figure; A (or Start) moves to the keeper,
/// the same, and A again ends the side's choice (<see cref="KitChosen"/>). B steps back one stage. A computer side takes
/// <see cref="TeamKits.Cpu"/>'s kit at once. While the two sides' kits clash a red line says so.</para>
/// <para>E18.h: the layout of the hack's 02/85 (Mednafen captures <c>artifacts/t358/dev/0285-*</c>, client y = NES y − 8; emulator probe of
/// the objects): the header, "n на n" and the score one tile right of the centre (<see cref="HackCentre"/>); the autoban row "Автобан?"
/// at x 64 with the arrow object at 136; the tabs at x 40 / 144 in light blue (<see cref="UiColors.Tab"/>), the white ▶ on the current one;
/// the lists at x 56 / 160 from y 72, every name white (used ones red), the marker "1"/"2" left of the cursor's name, a white ▶ there once
/// picked; the score at y 160; the four players of the teams under the cursors and the ball (<see cref="Players"/>).</para>
/// <para>E20.l: <see cref="UseNet"/> turns the screen into the lobby's Team select (NETPLAY.md §5): pad 0 steers only the own side
/// (its captain) and, on the host, a side without humans once the own side is done; side 1 picks after side 0 is done; nothing starts
/// here (the server moves on). Every choice is raised for the lobby (<see cref="NetPicked"/>, <see cref="NetKit"/>, <see cref="NetReady"/>,
/// <see cref="NetUnpicked"/>); the other sides come in with <see cref="ShowSide"/> and the server's series with <see cref="Rebase"/>.</para>
/// </summary>
public sealed class TeamSelectScreen : UiScreen
{
    /// <summary>E20.i: a side's stage: choosing the team, the field player's kit, the keeper's kit, done.</summary>
    public enum KitStage { Team, Field, Keeper, Done }

    /// <summary>E20.i: where the kits come from. <see cref="Initial"/>: a human side's kit for a team (side, team); <see cref="Cpu"/>: a
    /// computer side's kit (side, team, the other side's kit); <see cref="Clashes"/>: whether one shirt clashes with either opposing shirt.</summary>
    public sealed record TeamKits(Func<int, int, KitPick> Initial, Func<int, int, KitPick, KitPick> Cpu, Func<byte, KitPick, bool> ShirtClashes)
    {
        public bool Clashes(KitPick a, KitPick b) => ShirtClashes(a.Field, b) || ShirtClashes(a.Keeper, b);
    }

    /// <summary>T358's list order (cursor 0-13 on 02/85): team ids 0, 2, 3 ... 13, 1 (research/notes/T358-LINEUP.md).</summary>
    public static readonly int[] Order = { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 1 };

    public const int ListTop = 72, RowHeight = 16, Shown = 5;
    public static readonly int[] ListX = { 56, 160 };

    /// <summary>E18.h: the tabs' left edges (the ▶ cell; the label follows).</summary>
    public static readonly int[] TabX = { 40, 144 };

    private readonly MatchConfig _config;
    private readonly int[] _cursor = new int[2];
    private readonly KitStage[] _stage = new KitStage[2];
    private readonly KitPick[] _kits = new KitPick[2];

    /// <summary>E7.o: a row of the list: the classic team <paramref name="Look"/> (0-13) the match plays as and shows until E7.g, and for a
    /// mod team its stable id and name (null: the classic team itself). E7.x: <paramref name="Number"/> is the team's registry number in a
    /// network lobby (TeamPick, NETPLAY.md §5), -1: the look.</summary>
    public sealed record TeamRow(int Look, string? StableId = null, string? Name = null, int Number = -1, int Art = -1)
    {
        /// <summary>E7.x: the number a network pick sends.</summary>
        public int Pick => Number >= 0 ? Number : Look;
    }

    private readonly IReadOnlyList<TeamRow> _rows;
    private readonly TeamRow?[] _picked = new TeamRow?[2];

    /// <param name="rows">E7.o: the offered teams (registry order, hidden ones left out); null: the 14 classic teams in <see cref="Order"/>.</param>
    /// <param name="picked">E7.o: the stable ids of the sides' current picks (a mod team), to show them again.</param>
    public TeamSelectScreen(Strings text, MatchConfig config, Series series, TeamKits? kits = null, IReadOnlyList<TeamRow>? rows = null,
        string?[]? picked = null, bool reselecting = false) : base(text)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _rows = rows is { Count: > 0 } ? rows : Order.Select(t => new TeamRow(t)).ToList();
        Series = series ?? throw new ArgumentNullException(nameof(series));
        Kits = kits;
        Autoban = !reselecting && series.Games == 0 && config.Mode == MatchMode.Minibattle;
        BanCount = config.AutobanCount;
        Owners = 0x0F;
        for (int side = 0; side < 2; side++)
        {
            int look = series.Pick(side) >= 0 ? series.Pick(side) : reselecting ? config.Team(side) : Order[side];
            List<TeamRow> visible = VisibleRows();
            string? id = reselecting || series.Pick(side) >= 0 ? picked?[side] : null;
            int at = visible.FindIndex(r => r.Look == look && r.StableId == id);
            _cursor[side] = Math.Max(0, at >= 0 ? at : visible.FindIndex(r => r.Look == look));
            if (series.Pick(side) < 0) continue;
            _picked[side] = visible.Count > 0 ? visible[_cursor[side] % visible.Count] : null;
            _stage[side] = KitStage.Done;
            if (kits != null) _kits[side] = kits.Initial(side, series.Pick(side));
        }
        Init();
    }

    /// <summary>E20.i: the kit rules, or null (no T358 image: no kit stages).</summary>
    public TeamKits? Kits { get; }

    /// <summary>E20.i: a side's stage.</summary>
    public KitStage StageOf(int side) => _stage[side];

    /// <summary>E20.i: a side's kit (meaningful once its team is picked).</summary>
    public KitPick KitOf(int side) => _kits[side];

    /// <summary>E20.i: both sides have a team and their kits clash.</summary>
    public bool Clash => Kits != null && _stage[0] != KitStage.Team && _stage[1] != KitStage.Team && Kits.Clashes(_kits[0], _kits[1]);

    /// <summary>E20.i: a human side ended its kit choice: (side, team, kit), to be saved.</summary>
    public event Action<int, int, KitPick>? KitChosen;

    private bool Human(int side) => _config.Humans(side) > 0;

    public Series Series { get; private set; }

    /// <summary>E20.l: the lobby's Team select (see the class remarks).</summary>
    public bool Net { get; private set; }

    /// <summary>E20.l: the side this client's captain steers, or -1 (not a captain).</summary>
    public int OwnSide { get; private set; } = -1;

    /// <summary>E20.l: this client is the host: it picks for a side without humans.</summary>
    public bool NetHost { get; private set; }

    /// <summary>E20.l: a side's team was picked here (side, team).</summary>
    public event Action<int, int>? NetPicked;

    /// <summary>E20.l: a side's pick was taken back here (B from the field kit).</summary>
    public event Action<int>? NetUnpicked;

    /// <summary>E20.l: the own side's kit changed here.</summary>
    public event Action<int, KitPick>? NetKit;

    /// <summary>E20.l: the own side ended its choice (true) or stepped back from it (false).</summary>
    public event Action<int, bool>? NetReady;

    /// <summary>E20.l: makes this the lobby's Team select: pad 0 steers <paramref name="ownSide"/> (-1: none) and, when
    /// <paramref name="host"/>, a side without humans. The autoban question is the lobby's, not asked here.</summary>
    public void UseNet(int ownSide, bool host)
    {
        Net = true;
        OwnSide = ownSide is 0 or 1 && Human(ownSide) ? ownSide : -1;
        NetHost = host;
        Autoban = false;
    }

    /// <summary>E20.l: whether pad 0 steers <paramref name="side"/> here.</summary>
    public bool Steers(int side) => side == OwnSide || NetHost && !Human(side);

    /// <summary>E20.l: the server's series (bans, used teams, picks); the picks of the sides steered here stay this screen's, unless
    /// the other side took that team meanwhile (then that side is back at its list).</summary>
    public void Rebase(Series series)
    {
        var own = new int[2];
        for (int side = 0; side < 2; side++) own[side] = Series.Pick(side);
        Series = series ?? throw new ArgumentNullException(nameof(series));
        for (int side = 0; side < 2; side++)
        {
            if (!Steers(side)) continue;
            if (own[side] < 0) Series.ClearPick(side);
            else if (Series.CanPick(side, own[side])) Series.SetPick(side, own[side]);
            else { Series.ClearPick(side); _stage[side] = KitStage.Team; }
        }
        for (int side = 0; side < 2; side++)
            if (Series.Pick(side) < 0 && Visible().Count > 0) _cursor[side] %= Visible().Count;
    }

    /// <summary>E20.l: shows a side as the lobby has it: its team (-1: none, the list stays where it is), kit and stage. E7.x:
    /// <paramref name="number"/> is the side's registry number (LobbyState ModTeams: a mod team, -1: the classic team), null: the row
    /// picked here stays.</summary>
    public void ShowSide(int side, int team, KitPick kit, KitStage stage, int? number = null)
    {
        if (team >= 0 && Series.CanPick(side, team)) Series.SetPick(side, team);
        else { Series.ClearPick(side); team = -1; }
        if (team >= 0)
        {
            List<TeamRow> visible = VisibleRows();
            int at = number is >= 0 ? visible.FindIndex(r => r.Number == number)
                : number == null && _picked[side] is { } own && own.Look == team ? visible.IndexOf(own)
                : visible.FindIndex(r => r.Look == team && r.StableId == null);
            if (at < 0) at = visible.FindIndex(r => r.Look == team);
            if (at >= 0) { _cursor[side] = at; _picked[side] = visible[at]; }
        }
        _kits[side] = kit;
        _stage[side] = team < 0 ? KitStage.Team : stage;
    }

    /// <summary>The autoban question is asked (the series has no game yet, Minibattle only).</summary>
    public bool Autoban { get; private set; }
    public int BanCount { get; private set; }

    /// <summary>0: Команды, 1: Статистика.</summary>
    public int Tab { get; private set; }
    internal MinibattleSummary? Summary { get; set; }

    /// <summary>Both sides have picked and player 1 confirmed: the config with the teams.</summary>
    public event Action<MatchConfig>? Done;

    /// <summary>The team under a side's cursor.</summary>
    public int Under(int side) => UnderRow(side).Look;

    /// <summary>E7.o: the row under a side's cursor.</summary>
    public TeamRow UnderRow(int side)
    {
        List<TeamRow> visible = VisibleRows();
        return visible[_cursor[side] % visible.Count];
    }

    /// <summary>The classic teams (looks) of the visible rows.</summary>
    public List<int> Visible() => VisibleRows().Select(r => r.Look).ToList();

    /// <summary>E7.o: the rows not banned (a mod team shares its look's bans and used marks).</summary>
    public List<TeamRow> VisibleRows() => _rows.Where(r => !Series.IsBanned(r.Look)).ToList();

    /// <summary>E7.o: the stable id of a side's picked mod team, or null (a classic team or no pick).</summary>
    public string? PickedId(int side) => Series.Pick(side) >= 0 ? _picked[side]?.StableId : null;

    public MatchConfig ToConfig() => MatchConfigs.With(_config, team0: Series.Pick(0), team1: Series.Pick(1), autobanCount: BanCount);

    protected override void Build()
    {
        if (EditingSeries) { Elements.Add(new SeriesEditor(this)); return; }
        Strings t = Text;
        string mode = _config.Mode switch
        {
            MatchMode.PenaltyTournament => t["menu.pk_tournament"],
            MatchMode.PenaltyTraining => t["menu.pk_training"],
            _ => t["menu.minibattle"] + " " + (_config.Overtime ? t["teams.ot"] : "") + (_config.Penalties ? t["teams.pk"] : ""),
        };
        mode = mode.TrimEnd();
        Elements.Add(new UiHeader(mode) { Y = 16, X = HackCentre(UiHeader.Ball + " " + mode) });
        string Count(int side) => _config.Humans(side) == 0 ? t["menu.cpu"] : _config.Humans(side).ToString();
        string vs = t.Format("teams.vs", Count(0), Count(1));
        if (_config.Mode == MatchMode.Minibattle)
            vs += "  " + t.Format("menu.left_team", _config.HostTeam + 1);
        Elements.Add(new UiLabel(vs) { Y = 32, X = HackCentre(vs) });
        Elements.Add(new Bar(this) { Y = 48 });
        Elements.Add(new Lists(this) { Y = ListTop });
        string score = $"{Series.Wins(0):00}-{Series.Wins(1):00}";
        Elements.Add(new UiLabel(score) { Y = 160, X = HackCentre(score) });
        Elements.Add(new Players(this));
        Elements.Add(new ClashLine(this) { Y = 58 });
    }

    /// <summary>E20.i: the red line between the tabs and the lists while the two sides' kits clash.</summary>
    private sealed class ClashLine : UiElement
    {
        private readonly TeamSelectScreen _s;
        public ClashLine(TeamSelectScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (_s.CanEditSeries)
            {
                canvas.Centred(Y, _s.Text["teams.edit.hint"], UiColors.Tab);
                _s.Click(28, Y, 200, 11, _s.BeginEditor);
            }
            if (_s.Autoban || !_s.Clash) return;
            canvas.Centred(Y, _s.Text["teams.kit_clash"], UiColors.Used);
        }
    }

    /// <summary>E18.h: the hack's centring on 02/85: the centred tile column plus one (header, "1 на 1", score).</summary>
    public static int HackCentre(string text) => ((UiCanvas.DefaultWidth - UiCanvas.Measure(text)) / 2 & ~7) + 8;

    /// <summary>E18.h: the team a side's players show: its pick, else the team under its cursor (the hack's <c>$052C</c>).</summary>
    public int ShownTeam(int side) => Series.Pick(side) >= 0 ? Series.Pick(side) : Under(side);

    /// <summary>The side pad <paramref name="pad"/> steers now, or -1.</summary>
    public int SideOf(int pad)
    {
        if (Net)
        {
            // E20.l: pad 0 only: the first side steered here that is not done (side 0 picks first), else the last one steered.
            if (pad != 0) return -1;
            int last = -1;
            for (int s = 0; s < 2; s++)
            {
                if (!Steers(s)) continue;
                if (_stage[s] != KitStage.Done) return s;
                last = s;
            }
            return last;
        }
        bool human1 = _config.Humans(1) > 0;
        if (pad == 1 && human1) return 1;
        if (pad != 0) return -1;
        if (_stage[0] != KitStage.Done) return 0;
        return human1 ? 0 : 1;                                                  // player 1 chooses for a CPU team 2 after their own
    }

    private int _mousePad;
    internal override int PointerPad => !Net && !Autoban && SideOf(_mousePad) >= 0 ? _mousePad : 0;

    internal override bool CanDrop(Slot from, Slot to)
    {
        if (Autoban || Tab != 0 || from.Index != to.Index || from.Area == to.Area) return false;
        int side = from.Index, pad = !Net && side == 1 && Human(1) ? 1 : 0;
        if (SideOf(pad) != side || Net && side == 1 && _stage[0] != KitStage.Done) return false;
        if (from.Area == Area.Figure) return _stage[side] != KitStage.Team;
        var rows = VisibleRows();
        return from.Area == Area.Team && to.Area == Area.Figure && (uint)from.Id < rows.Count && Series.CanPick(side, rows[from.Id].Look);
    }

    internal override void Drop(Slot from, Slot to)
    {
        int side = from.Index;
        while (_stage[side] != KitStage.Team) StepBack(side);
        if (from.Area == Area.Team) PickByMouse(side, from.Id - _cursor[side]);
        else PlaySound(CancelSound);
    }

    private void PickByMouse(int side, int offset)
    {
        int pad = !Net && side == 1 && Human(1) ? 1 : 0;
        if (SideOf(pad) != side) return;
        _mousePad = pad;
        if (_stage[side] == KitStage.Team)
            _cursor[side] = UiElement.Cycle(_cursor[side], offset, Visible().Count);
        if (_stage[side] == KitStage.Done) Command(PadBits.B);
        else Command(PadBits.A);
        if (_stage[0] == KitStage.Done && _stage[1] == KitStage.Done) _mousePad = 0;
    }

    // The local editor works on a copy. Keep the identity of the live Series:
    // MatchRunner attaches the referee archive to that instance across games.
    private Series? _draft;
    private int _editSide, _editRow;
    public bool EditingSeries => _draft != null;
    private bool CanEditSeries => !Net && !Autoban && _config.Mode == MatchMode.Minibattle
        && _stage[0] == KitStage.Team && _stage[1] == KitStage.Team;

    private void BeginEditor()
    {
        if (!CanEditSeries) return;
        _draft = Series.Read(Series.ToBytes());
        _editSide = _editRow = 0;
        Init();
    }

    private void EditorPress(byte pressed)
    {
        if (_draft is not { } draft) return;
        if ((pressed & (PadBits.B | PadBits.Start)) != 0)
        {
            if ((pressed & PadBits.B) == 0)
            {
                for (int side = 0; side < 2; side++)
                {
                    Series.SetWins(side, draft.Wins(side));
                    foreach (int team in Order) Series.SetUsed(side, team, draft.IsUsed(side, team));
                }
            }
            _draft = null;
            Init();
            return;
        }
        if ((pressed & (PadBits.Left | PadBits.Right)) != 0) _editSide ^= 1;
        if ((pressed & PadBits.Up) != 0) _editRow = UiElement.Cycle(_editRow, -1, _rows.Count + 1);
        if ((pressed & PadBits.Down) != 0) _editRow = UiElement.Cycle(_editRow, 1, _rows.Count + 1);
        if (_editRow == 0)
        {
            int delta = (pressed & PadBits.A) != 0 ? 1 : (pressed & PadBits.Select) != 0 ? -1 : 0;
            if (delta != 0) draft.SetWins(_editSide, Math.Clamp(draft.Wins(_editSide) + delta, 0, _config.WinTarget - 1));
        }
        else if ((pressed & PadBits.A) != 0)
        {
            int team = _rows[_editRow - 1].Look;
            if (!draft.IsBanned(team)) draft.SetUsed(_editSide, team, !draft.IsUsed(_editSide, team));
        }
    }

    private sealed class SeriesEditor(TeamSelectScreen screen) : UiElement
    {
        public override void Draw(UiCanvas canvas, bool focused)
        {
            var draft = screen._draft!;
            var text = screen.Text;
            int side = screen._editSide, row = screen._editRow;
            canvas.Centred(8, text["teams.edit.title"], UiColors.Tab);
            canvas.Centred(24, text.Format("teams.edit.limit", screen._config.WinTarget - 1), UiColors.Text);
            for (int i = 0; i < 2; i++)
            {
                int column = i, x = 56 + 144 * i;
                canvas.Text(x - 24, 42, $"{i + 1}P  {draft.Wins(i):00}", side == i ? UiColors.Text : UiColors.Tab);
                if (row == 0 && side == i) canvas.Text(x - 36, 42, "▶", UiColors.Text);
                screen.Click(x - 32, 38, 84, 15, () => { screen._editSide = column; screen._editRow = 0; });
            }
            int top = Math.Clamp(row - 3, 0, Math.Max(0, screen._rows.Count - 5));
            for (int n = top; n < Math.Min(top + 5, screen._rows.Count); n++)
            {
                var team = screen._rows[n];
                int y = 62 + 16 * (n - top), index = n + 1;
                bool banned = draft.IsBanned(team.Look);
                string name = team.Name ?? text[$"team.{team.Look}"];
                while (name.Length > 0 && UiCanvas.Measure(name) > 104) name = name[..^1];
                canvas.Centred(y, name, banned ? UiColors.Used : row == index ? UiColors.Text : UiColors.Tab);
                for (int i = 0; i < 2; i++)
                {
                    int column = i, x = 44 + 160 * i;
                    bool used = draft.IsUsed(i, team.Look);
                    canvas.Text(x, y, banned ? "X" : used ? "+" : "-", banned || used ? UiColors.Used : UiColors.Text);
                    if (row == index && side == i) canvas.Text(x - 12, y, "▶", UiColors.Text);
                    screen.Click(x - 25, y - 3, 56, 14, () =>
                    {
                        screen._editSide = column;
                        screen._editRow = index;
                        screen.EditorPress(PadBits.A);
                    });
                }
            }
            canvas.Centred(146, text["teams.edit.legend"], UiColors.Tab);
            canvas.Centred(164, text["teams.edit.side"], UiColors.Text);
            canvas.Centred(180, text[row == 0 ? "teams.edit.wins" : "teams.edit.mark"], UiColors.Text);
            if (row == 0)
            {
                screen.Click(16, 176, 112, 14, () => screen.EditorPress(PadBits.A));
                screen.Click(128, 176, 112, 14, () => screen.EditorPress(PadBits.Select));
            }
            canvas.Centred(202, text["teams.edit.save"], UiColors.Text);
            screen.Click(8, 198, 140, 16, () => screen.EditorPress(PadBits.Start));
            screen.Click(148, 198, 100, 16, () => screen.EditorPress(PadBits.B));
        }
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if (EditingSeries)
        {
            if (pad == 0) EditorPress(pressed);
            return true;
        }
        if (pad == 0 && CanEditSeries && (pressed & PadBits.Select) != 0)
        {
            BeginEditor();
            return true;
        }
        if (Autoban)
        {
            if (pad != 0) return true;
            if ((pressed & PadBits.Left) != 0) BanCount = UiElement.Cycle(BanCount, -1, MatchConfig.MaxAutoban + 1);
            if ((pressed & PadBits.Right) != 0) BanCount = UiElement.Cycle(BanCount, 1, MatchConfig.MaxAutoban + 1);
            if ((pressed & PadBits.A) != 0)
            {
                Series.DrawBans(BanCount);
                Autoban = false;
                _cursor[0] = 0;
                _cursor[1] = Math.Min(1, Visible().Count - 1);
            }
            return true;
        }

        bool both = _stage[0] == KitStage.Done && _stage[1] == KitStage.Done;
        if (pad == 0 && both && !Net && (pressed & (PadBits.A | PadBits.Start)) != 0)
        {
            if (Clash) return true;                                             // E20.g: two humans in clashing kits do not start
            Done?.Invoke(ToConfig());
            return true;
        }
        int side = SideOf(pad);
        bool editing = side >= 0 && _stage[side] is KitStage.Field or KitStage.Keeper;
        if (pad == 0 && !editing && (pressed & (PadBits.Left | PadBits.Right)) != 0) Tab ^= 1;
        if (side < 0) return true;
        int count = Visible().Count;
        switch (_stage[side])
        {
            case KitStage.Team:
                if (Tab == 1)                                                   // E22.i: the stats are shown: no team is moved or picked
                {
                    if ((pressed & PadBits.B) != 0 && pad == 0) Tab = 0;
                    break;
                }
                if ((pressed & PadBits.Up) != 0) _cursor[side] = (_cursor[side] + count - 1) % count;
                if ((pressed & PadBits.Down) != 0) _cursor[side] = (_cursor[side] + 1) % count;
                if ((pressed & PadBits.A) != 0 && Series.CanPick(side, Under(side)))
                {
                    if (!Net || side == 0 || _stage[0] == KitStage.Done) Pick(side);   // E20.l: side 0 picks first in the lobby
                }
                else if ((pressed & PadBits.B) != 0)
                {
                    // B: player 1 takes back the CPU side's pick first (back into their own kit), then their own; with nothing picked it is "back".
                    if (side == 1 && pad == 0 && _stage[0] == KitStage.Done && (!Net || Steers(0))) StepBack(0);
                    else if (pad == 0) BackPressed();
                }
                break;
            case KitStage.Field:
            case KitStage.Keeper:
                bool keeper = _stage[side] == KitStage.Keeper;
                byte kit = _kits[side].For(keeper);
                int shirt = KitPick.Shirt(kit), shorts = KitPick.Shorts(kit);
                if ((pressed & PadBits.Left) != 0) shirt--;
                if ((pressed & PadBits.Right) != 0) shirt++;
                if ((pressed & PadBits.Up) != 0) shorts--;
                if ((pressed & PadBits.Down) != 0) shorts++;
                KitPick before = _kits[side];
                _kits[side] = _kits[side].With(keeper, KitPick.Of(shirt, shorts));
                if (Net && _kits[side] != before) NetKit?.Invoke(side, _kits[side]);
                if ((pressed & (PadBits.A | PadBits.Start)) != 0)
                {
                    _stage[side] = keeper ? KitStage.Done : KitStage.Keeper;
                    if (keeper) Finished(side);
                }
                else if ((pressed & PadBits.B) != 0) StepBack(side);
                break;
            case KitStage.Done:
                if ((pressed & PadBits.B) != 0) StepBack(side);
                break;
        }
        return true;
    }

    // E20.i: A on a team: a human side goes on to its kit (or is done without kit rules), a computer side takes its kit.
    private void Pick(int side)
    {
        Series.SetPick(side, Under(side));
        _picked[side] = UnderRow(side);
        if (Net) NetPicked?.Invoke(side, UnderRow(side).Pick);             // E7.x: the registry number
        if (Kits == null || Net && !Human(side))
        {
            _stage[side] = KitStage.Done;                                        // E20.l: the server draws a computer side's kit
            if (Net && Human(side)) NetReady?.Invoke(side, true);
            return;
        }
        if (Human(side))
        {
            _kits[side] = Kits.Initial(side, Under(side));
            _stage[side] = KitStage.Field;
            if (Net) NetKit?.Invoke(side, _kits[side]);
            return;
        }
        KitPick other = _stage[side ^ 1] == KitStage.Team ? Kits.Initial(side ^ 1, ShownTeam(side ^ 1)) : _kits[side ^ 1];
        _kits[side] = Kits.Cpu(side, Under(side), other);
        _stage[side] = KitStage.Done;
        Finished(side);
    }

    // B: one stage back (a computer side, or a side without kit rules, straight back to its list).
    private void StepBack(int side)
    {
        KitStage stage = _stage[side];
        if (stage == KitStage.Keeper || stage == KitStage.Done && Kits != null && Human(side))
            _stage[side] = stage == KitStage.Keeper ? KitStage.Field : KitStage.Keeper;
        else
        {
            Series.ClearPick(side);
            _picked[side] = null;
            _stage[side] = KitStage.Team;
            if (Net) NetUnpicked?.Invoke(side);
        }
        if (Net && stage == KitStage.Done && Human(side)) NetReady?.Invoke(side, false);
    }

    // A side is done: a human's kit is saved; a computer side that now clashes with a human's kit takes another one.
    private void Finished(int side)
    {
        if (Net && Human(side)) NetReady?.Invoke(side, true);
        if (Kits == null) return;
        if (Human(side)) KitChosen?.Invoke(side, Series.Pick(side), _kits[side]);
        if (Net) return;                                                        // E20.l: the server re-rolls a computer side
        int other = side ^ 1;
        if (!Human(other) && _stage[other] == KitStage.Done && Kits.Clashes(_kits[0], _kits[1]))
            _kits[other] = Kits.Cpu(other, Series.Pick(other), _kits[side]);
    }

    private void BackPressed() => GoBack?.Invoke();

    /// <summary>Player 1 pressed B with nothing to take back.</summary>
    public event Action? GoBack;

    /// <summary>T358-SPRITES.md: type 5 frame 2 is the arrow ▶.</summary>
    private const int Arrow = 2;

    // The autoban question, or the tabs.
    private sealed class Bar : UiElement
    {
        private readonly TeamSelectScreen _s;
        public Bar(TeamSelectScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            if (_s.Autoban)
            {
                string value = _s.BanCount == 0 ? t["menu.no"] : t["menu.yes"] + " " + _s.BanCount.ToString("00");
                _s.Arrows(56, Y - 3, 150, 15);
                canvas.Text(64, Y, t["teams.autoban"], UiColors.Text);
                if (canvas.Sprites) canvas.Objects.Add(new UiObject(T358SpriteImage.MenuType, Arrow, 136, Y + 8));  // the hack's arrow object
                else canvas.Text(136, Y, "▶", UiColors.Text);
                canvas.Text(144, Y, value, UiColors.Text);
                return;
            }
            for (int tab = 0; tab < 2; tab++)
            {
                int index = tab;
                if (_s._stage[0] is not (KitStage.Field or KitStage.Keeper))
                    _s.Click(TabX[tab], Y - 3, 96, 14, () => { _s.Tab = index; _s.PlaySound(ChooseSound); });
                if (_s.Tab == tab) canvas.Text(TabX[tab], Y, "▶", UiColors.Text);
                canvas.Text(TabX[tab] + 8, Y, t[tab == 0 ? "teams.tab.teams" : "teams.tab.stats"], UiColors.Tab);
            }
        }
    }

    private sealed class Lists : UiElement
    {
        private readonly TeamSelectScreen _s;
        public Lists(TeamSelectScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (_s.Autoban) return;
            Strings t = _s.Text;
            if (_s.Tab == 1)
            {
                Series s = _s.Series;
                int used = Order.Count(t => s.IsUsed(0, t) || s.IsUsed(1, t)), banned = Order.Count(s.IsBanned);
                if (!_s.Net && _s.Summary is { } summary)
                {
                    canvas.Centred(Y, t.Format("teams.stats.played", s.Games, banned), UiColors.Text);
                    canvas.Centred(Y + 12, t.Format("teams.stats.marked", used), UiColors.Text);
                    void Pair(int y, string key, MinibattleSummary.Pair? pair)
                    {
                        canvas.Text(20, y, t[key], UiColors.Tab);
                        string score = pair == null ? "—" : $"{pair.First}-{pair.Second}";
                        canvas.Text(236 - UiCanvas.Measure(score), y, score, UiColors.Text);
                    }
                    Pair(Y + 28, "teams.stats.goals", summary.Goals);
                    Pair(Y + 40, "teams.stats.away", summary.Away);
                    Pair(Y + 52, summary.LastShootout ? "teams.stats.pk" : "teams.stats.last", summary.Last);
                    if (!summary.Complete || summary.Edited(s))
                        canvas.Centred(Y + 68, t[summary.Complete ? "teams.stats.edited" : "teams.stats.gaps"], UiColors.Used);
                    return;
                }
                canvas.Centred(Y, t.Format("teams.games", s.Games), UiColors.Text);
                canvas.Centred(Y + RowHeight, t.Format("teams.used", used), UiColors.Text);
                canvas.Centred(Y + 2 * RowHeight, t.Format("teams.banned", banned), UiColors.Text);
                return;
            }
            List<TeamRow> visible = _s.VisibleRows();
            int shown = Math.Min(Shown, visible.Count);
            for (int side = 0; side < 2; side++)
            {
                bool picked = _s.Series.Pick(side) >= 0;
                for (int row = 0; row < shown; row++)
                {
                    int offset = row - shown / 2;
                    int index = UiElement.Cycle(_s._cursor[side], offset, visible.Count);
                    TeamRow entry = visible[index];
                    int y = Y + (row + (Shown - shown) / 2) * RowHeight;
                    int team = side;
                    _s.SlotAt(Area.Team, side, index, entry.Name ?? t[$"team.{entry.Look}"], ListX[side] - 8, y - 2, 98, RowHeight);
                    int pad = !_s.Net && side == 1 && _s.Human(1) ? 1 : 0;
                    if (_s.SideOf(pad) == side && (!picked || offset == 0) && (picked || _s.Series.CanPick(side, entry.Look)))
                        _s.Click(ListX[side] - 8, y - 2, 98, RowHeight, () => _s.PickByMouse(team, offset));
                    byte colour = _s.Series.IsUsed(side, entry.Look) ? UiColors.Used : UiColors.Text;
                    canvas.Text(ListX[side], y, entry.Name ?? t[$"team.{entry.Look}"], colour);
                    if (offset != 0) continue;
                    if (picked) canvas.Text(ListX[side] - 8, y, "▶", UiColors.Text);
                    else canvas.Marker(ListX[side] - 8, y, side);
                }
            }
        }
    }

    /// <summary>E18.h: the players of 02/85 (emulator probe): per side a field player (objects 0/1, frame 0, character 0) at (96, 200) /
    /// (168, 200) and a goalkeeper (objects 10/11, frame $50, character 5) at (56, 216) / (208, 216), with the heads of the team the side
    /// shows (<see cref="ShownTeam"/>) and the menu kit, side 1 not mirrored (facing left), and the ball (type 1 frame 0) at (132, 208). Hack y − 7 on the canvas.</summary>
    private sealed class Players : UiElement
    {
        private readonly TeamSelectScreen _s;
        public Players(TeamSelectScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (!canvas.Sprites) return;
            for (int side = 0; side < 2; side++)
            {
                int team = _s.ShownTeam(side), field = T358SpriteImage.MenuKits[side], keeper = field;
                KitStage stage = _s._stage[side];
                if (_s.Kits != null)
                {
                    // E20.i: the side's kit once its team is picked; before, the kit the team under the cursor would start with.
                    KitPick kit = stage == KitStage.Team ? _s.Kits.Initial(side, team) : _s._kits[side];
                    field = kit.Field;
                    keeper = kit.Keeper;
                }
                int fx = side == 0 ? 96 : 168, kx = side == 0 ? 56 : 208;
                int pad = !_s.Net && side == 1 && _s.Human(1) ? 1 : 0;
                if (stage is KitStage.Field or KitStage.Keeper && _s.SideOf(pad) == side)
                {
                    int cx = stage == KitStage.Field ? fx : kx;
                    int cy = stage == KitStage.Field ? 176 : 192;
                    _s.Hit(cx - 16, cy - 14, 32, 30, (click, at) =>
                    {
                        if (!click) return;
                        _s._mousePad = pad;
                        _s.Command(at < cx ? PadBits.Left : PadBits.Right);
                    });
                }
                var shown = _s.Series.Pick(side) < 0 ? _s.UnderRow(side) : _s._picked[side];
                if (!_s.Autoban && _s.Tab == 0)
                    _s.SlotAt(Area.Figure, side, _s.Series.Pick(side), shown?.Name ?? _s.Text[$"team.{team}"],
                        side == 0 ? 34 : 146, 155, 88, 59);
                if (shown is { Art: >= 0 } && shown.Look == team) team = shown.Art;
                canvas.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0, fx, 200 - 7, team, 0, Kit: field, Facing: side == 1));
                canvas.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0x50, kx, 216 - 7, team, TeamLineup.Goalkeeper,
                    Keeper: true, Kit: keeper, Facing: side == 1));
                if (stage == KitStage.Field) canvas.Marker(fx - 16, 176, side);   // E20.i: the figure being dressed
                else if (stage == KitStage.Keeper) canvas.Marker(kx - 16, 192, side);
            }
            canvas.Objects.Add(new UiObject(T358SpriteImage.BallType, 0, 132, 208 - 7));
        }
    }
}
