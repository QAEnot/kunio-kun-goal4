using System;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

public sealed class StatisticsScreen : UiScreen
{
    internal enum Page { Match, Series, Players, Timeline, Card, Pick, Compare, Archive }
    internal Page Current { get; private set; } = Page.Archive;
    private readonly ReviewEntry[] _entries;
    private readonly bool _archive;
    private int _selected, _cursor, _first, _section;
    private bool _seriesPlayers;
    private ReviewTotals _match = null!, _series = null!;
    private ReviewEntry Game => _entries[_selected];
    private ReviewPlayer[] Players => (_seriesPlayers ? _series : _match).Players;
    public event Action? Closed;
    public event Func<ReviewEntry, bool, bool>? OpenHtml;
    private bool SeriesHtml => Current == Page.Series && Game.Report.Mode == "minibattle";
    private bool _htmlFailed;

    private sealed record Metric(string Name, Func<Counters, long> Value);
    private static readonly Metric[][] Sections =
    [
        [
            new("time", c => c.PossessionFrames), new("goals", c => c.Goals), new("assists", c => c.Assists),
            new("passes", c => c.Passes), new("shots", c => c.Shots), new("miss", c => c.Missed),
            new("stopped", c => c.BlockedByOpponent), new("ownGoal", c => c.OwnGoals)
        ],
        [
            new("blocks", c => c.Blocks), new("defence", c => c.SuccessfulDefences),
            new("fouls", c => c.Fouls), new("freeKickFoul", c => c.FreeKickFouls),
            new("penaltyFoul", c => c.PenaltyFouls)
        ],
        [
            new("catch", c => c.Caught.Total), new("caughtNormal", c => c.Caught.Normal),
            new("caughtSuper", c => c.Caught.Super), new("caughtPass", c => c.Caught.PassShot),
            new("deflect", c => c.Deflected.Total), new("savedNormal", c => c.Deflected.Normal),
            new("savedSuper", c => c.Deflected.Super), new("savedPass", c => c.Deflected.PassShot)
        ],
        [
            new("throwIn", c => c.ThrowIns), new("lostThrow", c => c.ThrowInsConceded),
            new("goalKick", c => c.GoalKicks), new("lostKick", c => c.GoalKicksConceded),
            new("corner", c => c.Corners), new("lostCorner", c => c.CornersConceded)
        ],
        [
            new("attempts", c => c.PenaltyMode.Attempts), new("goals", c => c.PenaltyMode.Goals),
            new("miss", c => c.PenaltyMode.Missed), new("attemptsSaved", c => c.PenaltyMode.AttemptsSaved),
            new("shots", c => c.PenaltyMode.Shots), new("stopped", c => c.PenaltyMode.SavedByOpponent),
            new("catch", c => c.PenaltyMode.Caught), new("deflect", c => c.PenaltyMode.Deflected)
        ]
    ];

    public StatisticsScreen(Strings text, ReviewEntry[] entries, string? selected) : base(text)
    {
        _entries = entries;
        _archive = selected == null;
        int index = Array.FindIndex(entries, e => e.Report.MatchId == selected);
        if (index >= 0) Open(index);
        Init();
    }

    private void Open(int index)
    {
        _selected = index;
        _match = new ReviewTotals([Game.Report]);
        _series = new ReviewTotals(_entries.Where(e => e.Report.SeriesId == Game.Report.SeriesId).Select(e => e.Report).ToArray());
        Current = Page.Match;
        _cursor = 0;
        _section = FirstSection;
        _seriesPlayers = false;
    }

    private int FirstSection => Game.Report.Mode == "penaltyTournament" ? Sections.Length - 1 : 0;
    protected override void Build() => Elements.Add(new Body(this));

    private static int Move(int at, int step, int count) => count == 0 ? 0 : (at + count + step % count) % count;

    protected override bool Handle(int pad, byte pressed)
    {
        int x = (pressed & PadBits.Right) != 0 ? 1 : (pressed & PadBits.Left) != 0 ? -1 : 0;
        int y = (pressed & PadBits.Down) != 0 ? 1 : (pressed & PadBits.Up) != 0 ? -1 : 0;
        bool choose = (pressed & (PadBits.A | PadBits.Start)) != 0;
        _htmlFailed = false;
        if ((pressed & PadBits.B) != 0)
        {
            switch (Current)
            {
                case Page.Compare: Current = Page.Pick; break;
                case Page.Pick: _cursor = _first; Current = Page.Card; break;
                case Page.Card: Current = Page.Players; break;
                case Page.Archive: Closed?.Invoke(); break;
                default:
                    if (_archive) { _cursor = _selected; Current = Page.Archive; }
                    else Closed?.Invoke();
                    break;
            }
        }
        else if ((pressed & PadBits.Select) != 0 && (Current == Page.Match || SeriesHtml ||
            (Current == Page.Archive && _archive && _entries.Length > 0)))
            _htmlFailed = OpenHtml?.Invoke(Current == Page.Archive ? _entries[_cursor] : Game, SeriesHtml) != true;
        else if (Current == Page.Archive)
        {
            _cursor = Move(_cursor, y + x * 6, _entries.Length);
            if (choose && _archive && _entries.Length > 0) Open(_cursor);
        }
        else if (x != 0 && Current <= Page.Timeline)
        {
            Current = (Page)Move((int)Current, x, 4);
            _cursor = 0;
            _section = FirstSection;
        }
        else if (Current is Page.Players or Page.Pick)
        {
            if (Current == Page.Players && (pressed & PadBits.Select) != 0)
            {
                _seriesPlayers = !_seriesPlayers;
                _cursor = 0;
            }
            _cursor = Move(_cursor, y, Players.Length);
            if (choose && Players.Length > 0)
            {
                if (Current == Page.Players) { _first = _cursor; Current = Page.Card; }
                else if (_cursor != _first) Current = Page.Compare;
                _section = FirstSection;
            }
        }
        else if (Current == Page.Timeline)
        {
            _cursor = Move(_cursor, y != 0 ? y : choose ? 7 : 0, Game.Read().Events.Length);
        }
        else if (choose && Current == Page.Card && Players.Length > 1)
        {
            Current = Page.Pick;
            _cursor = Move(_first, 1, Players.Length);
        }
        else if (choose && Current is Page.Match or Page.Series)
        {
            _seriesPlayers = Current == Page.Series;
            Current = Page.Players;
            _cursor = 0;
        }
        else _section = Move(_section, y != 0 ? y : x, Sections.Length);
        return true;
    }

    private sealed class Body(StatisticsScreen screen) : UiElement
    {
        public override void Draw(UiCanvas canvas, bool focused) => screen.Draw(canvas);
    }

    private string T(string key) => Text["stats." + key.ToLowerInvariant()];
    private static string Cut(string value, int length) =>
        new(value.Take(length).Select(c => char.IsControl(c) ? ' ' : c).ToArray());
    private static string Clock(long seconds) => $"{seconds / 60}:{seconds % 60:00}";
    private static string Number(Metric metric, Counters[] lines)
    {
        long n = lines.Sum(metric.Value);
        return metric.Name == "time" ? Clock(n * 10000 / 600988) : n.ToString();
    }

    private void Draw(UiCanvas c)
    {
        c.Fill(8, 8, 240, 18, UiColors.Board);
        if (Current <= Page.Timeline) Arrows(8, 8, 240, 18);
        if (Current == Page.Archive) { Archive(c); return; }
        string header = Current switch
        {
            Page.Match => $"{T("match")} {Game.Report.Game}",
            Page.Series => $"{T("series")} ({_series.Teams[0].Length})",
            Page.Players => T("players") + " / " + T(_seriesPlayers ? "series" : "match"),
            Page.Timeline => T("timeline"),
            Page.Pick => T("pick"),
            Page.Card => T("card"),
            _ => T("compare")
        };
        c.Centred(13, Cut(header, 26), UiColors.Background);
        if (Current <= Page.Timeline)
        {
            for (int i = 0; i < 5; i++)
            {
                c.Fill(16 + i, 16 - i, 1, i * 2 + 1, UiColors.Background);
                c.Fill(239 - i, 16 - i, 1, i * 2 + 1, UiColors.Background);
            }
        }
        switch (Current)
        {
            case Page.Pick:
            case Page.Players: Roster(c); break;
            case Page.Timeline: Events(c); break;
            default: Table(c); break;
        }
    }

    private void Footer(UiCanvas c, string hint)
    {
        if (Current == Page.Match || SeriesHtml)
            Click(8, 196, 240, 24, () => Command(PadBits.Select));
        else if (Current is Page.Card or Page.Players or Page.Pick || Current == Page.Archive && _archive && _entries.Length > 0)
            Click(8, 196, 240, 24, () => Command(PadBits.A));
        else if (Current == Page.Archive)
            Click(8, 196, 240, 24, () => Command(PadBits.B));
        c.Dots(12, 244, 194, UiColors.Tab);
        c.Centred(204, Cut(_htmlFailed ? T("htmlerror") : hint, 30), UiColors.Tab);
    }

    private static string Pair(string a, string b) => Cut(a, 13).PadRight(13) + "  " + Cut(b, 13).PadLeft(13);

    private void Archive(UiCanvas c)
    {
        c.Centred(13, T("title") + " / " + T("archive"), UiColors.Background);
        if (_entries.Length == 0 || !_archive)
        {
            c.Centred(86, T(_archive ? "empty" : "unavailable"), UiColors.Text);
            if (_archive) c.Centred(108, T("enable"), UiColors.Tab);
            Footer(c, T("back"));
            return;
        }
        int start = _cursor / 6 * 6;
        for (int i = start; i < Math.Min(start + 6, _entries.Length); i++)
        {
            int y = 33 + (i - start) * 27;
            int index = i;
            Hit(8, y - 3, 240, 25, (click, _) => { _cursor = index; if (click) Command(PadBits.A); });
            var entry = _entries[i];
            var a = entry.Report.Teams[0];
            var b = entry.Report.Teams[1];
            if (i == _cursor) { c.Fill(8, y - 3, 240, 25, UiColors.Board); c.Marker(10, y + 6); }
            string mode = entry.Report.Mode switch { "penaltyTournament" => "tournament", "career" => "career", _ => "match" };
            c.Text(22, y, $"{entry.Started:dd.MM.yy HH:mm}  {T(mode)} {entry.Report.Game}", i == _cursor ? UiColors.Background : UiColors.Tab);
            c.Text(22, y + 11, $"{Cut(a.Name, 10),-10} {a.Score}:{b.Score} {Cut(b.Name, 10)}", i == _cursor ? UiColors.Background : UiColors.Text);
        }
        Footer(c, $"{_cursor + 1}/{_entries.Length}  {T("open")}");
    }

    private string Identity(ReviewPlayer player)
    {
        var p = player.Who;
        return player.Overall ? T("all") : $"{p.Role}{p.MatchNumber ?? p.Position + 1} {Cut(p.CharacterName, 9)}";
    }

    internal override bool CanDrop(Slot from, Slot to) =>
        Current == Page.Players && from.Area == Area.Compare && to.Area == Area.Compare && from.Index != to.Index;

    internal override void Drop(Slot from, Slot to)
    {
        _first = from.Index;
        _cursor = to.Index;
        _section = FirstSection;
        Current = Page.Compare;
        PlaySound(ChooseSound);
    }

    private void Roster(UiCanvas c)
    {
        var players = Players;
        int start = _cursor / 8 * 8;
        c.Centred(33, T("roster") + $"  {(players.Length == 0 ? 0 : _cursor + 1)}/{players.Length}", UiColors.Tab);
        for (int i = start; i < Math.Min(start + 8, players.Length); i++)
        {
            int y = 51 + (i - start) * 16;
            int index = i;
            Hit(8, y - 3, 240, 15, (click, _) => { _cursor = index; if (click) Command(PadBits.A); });
            var p = players[i];
            SlotAt(Area.Compare, i, p.Team, Identity(p), 8, y - 3, 240, 15);
            if (i == _cursor) { c.Fill(8, y - 3, 240, 14, UiColors.Board); c.Marker(10, y); }
            byte color = Current == Page.Pick && i == _first ? UiColors.Dim : i == _cursor ? UiColors.Background : UiColors.Text;
            c.Text(22, y, $"{p.Team + 1} {Cut(p.Who.Player, 10),-10} {Identity(p)}", color);
        }
        if (players.Length > 0)
        {
            var p = players[_cursor];
            c.Centred(182, Cut(p.Overall ? p.Who.Player : $"{p.TeamName}  {p.Who.MatchNumber ?? p.Who.Shirt} {p.Who.CharacterName}", 29), UiColors.Tab);
        }
        Footer(c, T(Current == Page.Pick ? "choose" : "show"));
    }

    private void Table(UiCanvas c)
    {
        Counters[] left;
        Counters[]? right = null;
        if (Current is Page.Match or Page.Series)
        {
            Click(12, 28, 232, 32, () => Command(PadBits.A));
            var totals = Current == Page.Match ? _match : _series;
            string Name(int i) => totals.Teams[i].All(t => t.TeamId == totals.Teams[i][0].TeamId)
                ? totals.Teams[i][0].Name : T("team") + " " + (i + 1);
            int Score(int i) => Current == Page.Series ? totals.Wins[i] : totals.Teams[i][0].Score;
            c.Centred(33, Pair(Name(0), Name(1)), UiColors.Text);
            c.Centred(46, $"{T(Current == Page.Series ? "wins" : "score")}  {Score(0)} : {Score(1)}", UiColors.Picked);
            left = totals.Teams[0].Select(t => t.Stats).ToArray();
            right = totals.Teams[1].Select(t => t.Stats).ToArray();
        }
        else
        {
            var a = Players[_first];
            left = a.Lines;
            if (Current == Page.Compare)
            {
                var b = Players[_cursor];
                right = b.Lines;
                c.Centred(33, Pair($"{a.Team + 1} {a.Who.Player}", $"{b.Team + 1} {b.Who.Player}"), UiColors.Text);
                c.Centred(46, Pair(Identity(a), Identity(b)), UiColors.Picked);
            }
            else
            {
                c.Centred(33, Cut($"{a.Team + 1} {a.Who.Player}", 29), UiColors.Text);
                c.Centred(46, Cut($"{a.TeamName} {Identity(a)}", 29), UiColors.Picked);
            }
        }

        c.Fill(12, 60, 232, 14, UiColors.Tab);
        c.Centred(63, $"{T("section" + _section)}   {_section + 1}/{Sections.Length}", UiColors.Background);
        int y = 81;
        foreach (var m in Sections[_section])
        {
            string value = Number(m, left);
            if (right == null)
            {
                c.Text(28, y, T(m.Name), UiColors.Tab);
                c.Text(224 - UiCanvas.Measure(value), y, value, UiColors.Text);
            }
            else
            {
                c.Text(14, y, value, UiColors.Star);
                c.Centred(y, T(m.Name), UiColors.Text);
                string other = Number(m, right);
                c.Text(242 - UiCanvas.Measure(other), y, other, UiColors.Star);
            }
            y += 14;
        }
        Footer(c, T(Current switch { Page.Card => "versus", Page.Compare => "scroll", Page.Match => "html", _ when SeriesHtml => "html", _ => "tabs" }));
    }

    private void Events(UiCanvas c)
    {
        var review = Game.Read();
        var events = review.Events;
        Participant? Who(int? id) => Game.Report.Rows.FirstOrDefault(r => r.Participant.Id == id)?.Participant;
        string Actor(int? id) => Who(id) is { } p ? $"{Game.Report.Teams[p.Side].Team + 1} {Cut(p.Player, 9)} {Cut(p.CharacterName, 9)}" : "";
        c.Centred(33, (review.Truncated ? T("partial") : T("events")) + $"  {(events.Length == 0 ? 0 : _cursor + 1)}/{events.Length}", UiColors.Tab);
        int start = _cursor / 7 * 7;
        for (int i = start; i < Math.Min(start + 7, events.Length); i++)
        {
            int y = 50 + (i - start) * 14;
            var e = events[i];
            if (i == _cursor) { c.Fill(8, y - 3, 240, 14, UiColors.Board); c.Marker(10, y); }
            string time = e.Shootout ? "PK" : $"{e.Half} {Clock(e.ClockSeconds)}";
            string label = Text.Has("stats." + e.Event.ToLowerInvariant()) ? T(e.Event) : Cut(e.Event, 13);
            string who = Who(e.Actor) is { } p ? $"{Game.Report.Teams[p.Side].Team + 1}-{p.MatchNumber ?? p.Shirt}" : "";
            c.Text(22, y, $"{time,-7}{Cut(label, 14),-14} {who}", i == _cursor ? UiColors.Background : UiColors.Text);
        }
        if (events.Length > 0)
        {
            var e = events[_cursor];
            c.Dots(12, 244, 148, UiColors.Tab);
            c.Centred(155, Actor(e.Actor), UiColors.Text);
            string prefix = e.Event switch { "goal" => T("assist"), "corner" or "throwIn" or "goalKick" => T("last"), _ => "+" };
            if (e.Other != null) c.Centred(168, Cut(prefix + " " + Actor(e.Other), 30), UiColors.Tab);
            if (e.Event == "corner") c.Centred(181, T(e.Detail == 0 ? "top" : "bottom"), UiColors.Picked);
            else if (e.Shot is "super" or "passShot" or "normal") c.Centred(181, T(e.Shot), UiColors.Picked);
        }
        Footer(c, T("more"));
    }
}
