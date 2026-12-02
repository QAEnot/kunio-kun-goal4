using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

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
/// Not here yet: the team sprites and the kit colours (E16), the statistics editor on SELECT.
/// </summary>
public sealed class TeamSelectScreen : UiScreen
{
    /// <summary>T358's list order (cursor 0-13 on 02/85): team ids 0, 2, 3 ... 13, 1 (research/notes/T358-LINEUP.md).</summary>
    public static readonly int[] Order = { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 1 };

    public const int ListTop = 64, RowHeight = 16, Shown = 5;
    public static readonly int[] ListX = { 24, 136 };

    private readonly MatchConfig _config;
    private readonly int[] _cursor = new int[2];

    public TeamSelectScreen(Strings text, MatchConfig config, Series series) : base(text)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        Series = series ?? throw new ArgumentNullException(nameof(series));
        Autoban = series.Games == 0 && config.Mode == MatchMode.Minibattle;
        BanCount = config.AutobanCount;
        Owners = 0x0F;
        for (int side = 0; side < 2; side++) _cursor[side] = Math.Max(0, Visible().IndexOf(series.Pick(side) >= 0 ? series.Pick(side) : side == 0 ? Order[0] : Order[1]));
        Init();
    }

    public Series Series { get; }

    /// <summary>The autoban question is asked (the series has no game yet, Minibattle only).</summary>
    public bool Autoban { get; private set; }
    public int BanCount { get; private set; }

    /// <summary>0: Команды, 1: Статистика.</summary>
    public int Tab { get; private set; }

    /// <summary>Both sides have picked and player 1 confirmed: the config with the teams.</summary>
    public event Action<MatchConfig>? Done;

    /// <summary>The team under a side's cursor.</summary>
    public int Under(int side) => Visible()[_cursor[side] % Visible().Count];

    public List<int> Visible() => Order.Where(t => !Series.IsBanned(t)).ToList();

    public MatchConfig ToConfig() => MatchConfigs.With(_config, team0: Series.Pick(0), team1: Series.Pick(1), autobanCount: BanCount);

    protected override void Build()
    {
        Strings t = Text;
        string mode = _config.Mode switch
        {
            MatchMode.PenaltyTournament => t["menu.pk_tournament"],
            MatchMode.PenaltyTraining => t["menu.pk_training"],
            _ => t["menu.minibattle"] + " " + (_config.Overtime ? t["teams.ot"] : "") + (_config.Penalties ? t["teams.pk"] : ""),
        };
        Elements.Add(new UiHeader(mode.TrimEnd()) { Y = 8 });
        string Count(int side) => _config.Humans(side) == 0 ? t["menu.cpu"] : _config.Humans(side).ToString();
        Elements.Add(new UiLabel(t.Format("teams.vs", Count(0), Count(1))) { Y = 24 });
        Elements.Add(new Bar(this) { Y = 44 });
        Elements.Add(new Lists(this) { Y = ListTop });
        Elements.Add(new UiLabel($"{Series.Wins(0):00}-{Series.Wins(1):00}") { Y = 152 });
        Elements.Add(new UiLabel(t["teams.ready"], UiColors.Other) { Y = 200 });
    }

    /// <summary>The side pad <paramref name="pad"/> steers now, or -1.</summary>
    public int SideOf(int pad)
    {
        bool human1 = _config.Humans(1) > 0;
        if (pad == 1 && human1) return 1;
        if (pad != 0) return -1;
        if (Series.Pick(0) < 0) return 0;
        return human1 ? 0 : 1;                                                  // player 1 chooses for a CPU team 2 after their own
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if (Autoban)
        {
            if (pad != 0) return true;
            if ((pressed & PadBits.Left) != 0) BanCount = Math.Max(0, BanCount - 1);
            if ((pressed & PadBits.Right) != 0) BanCount = Math.Min(MatchConfig.MaxAutoban, BanCount + 1);
            if ((pressed & PadBits.A) != 0)
            {
                Series.DrawBans(BanCount);
                Autoban = false;
                _cursor[0] = 0;
                _cursor[1] = Math.Min(1, Visible().Count - 1);
            }
            return true;
        }

        bool both = Series.Pick(0) >= 0 && Series.Pick(1) >= 0;
        if (pad == 0 && both && (pressed & (PadBits.A | PadBits.Start)) != 0)
        {
            Done?.Invoke(ToConfig());
            return true;
        }
        if (pad == 0 && (pressed & (PadBits.Left | PadBits.Right)) != 0) Tab ^= 1;
        int side = SideOf(pad);
        if (side < 0) return true;
        int count = Visible().Count;
        if (Series.Pick(side) < 0)
        {
            if ((pressed & PadBits.Up) != 0) _cursor[side] = (_cursor[side] + count - 1) % count;
            if ((pressed & PadBits.Down) != 0) _cursor[side] = (_cursor[side] + 1) % count;
            if ((pressed & PadBits.A) != 0 && Series.CanPick(side, Under(side))) Series.SetPick(side, Under(side));
            else if ((pressed & PadBits.B) != 0)
            {
                // B: player 1 takes back the CPU side's pick first, then their own; with nothing picked it is "back".
                if (side == 1 && pad == 0 && Series.Pick(0) >= 0) Series.ClearPick(0);
                else if (pad == 0) BackPressed();
            }
        }
        else if ((pressed & PadBits.B) != 0) Series.ClearPick(side);
        return true;
    }

    private void BackPressed() => GoBack?.Invoke();

    /// <summary>Player 1 pressed B with nothing to take back.</summary>
    public event Action? GoBack;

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
                string line = t["teams.autoban"] + " ▶" + value;
                canvas.Centred(Y, line, UiColors.Text);
                return;
            }
            string teams = t["teams.tab.teams"], stats = t["teams.tab.stats"];
            canvas.Text(24, Y, (_s.Tab == 0 ? "▶" : " ") + teams, _s.Tab == 0 ? UiColors.Text : UiColors.Other);
            canvas.Text(136, Y, (_s.Tab == 1 ? "▶" : " ") + stats, _s.Tab == 1 ? UiColors.Text : UiColors.Other);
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
                canvas.Centred(Y, t.Format("teams.games", s.Games), UiColors.Text);
                canvas.Centred(Y + RowHeight, t.Format("teams.used", used), UiColors.Text);
                canvas.Centred(Y + 2 * RowHeight, t.Format("teams.banned", banned), UiColors.Text);
                return;
            }
            List<int> visible = _s.Visible();
            int shown = Math.Min(Shown, visible.Count);
            for (int side = 0; side < 2; side++)
            {
                bool picked = _s.Series.Pick(side) >= 0;
                for (int row = 0; row < shown; row++)
                {
                    int offset = row - shown / 2;
                    int team = visible[((_s._cursor[side] + offset) % visible.Count + visible.Count) % visible.Count];
                    int y = Y + (row + (Shown - shown) / 2) * RowHeight;
                    byte colour = _s.Series.IsUsed(side, team) ? UiColors.Used : offset == 0 ? UiColors.Text : UiColors.Other;
                    canvas.Text(ListX[side], y, t[$"team.{team}"], colour);
                    if (offset != 0) continue;
                    canvas.Text(ListX[side] - 8, y, picked ? "★" : "▶", UiColors.Text);
                }
            }
        }
    }
}
