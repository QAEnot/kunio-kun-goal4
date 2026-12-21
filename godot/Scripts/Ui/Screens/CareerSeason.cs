using System;
using Kunio.Client.Input;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

internal sealed partial class CareerScreen
{
    private int _difficulty, _humans, _beforeHistory;
    private Page _previousPage;
    private UiScreen? _detail;
    private byte _tune;
    internal bool ExtraMusic { get; set; }
    internal event Action<Audio.Song?>? Preview;
    internal string Track { get; private set; } = "";
    internal bool RememberMusic { get; set; }

    private string Mode(int humans, int difficulty) => T("mode." + humans) + "   " + T("level." + difficulty);

    private void History()
    {
        _previousPage = Current;
        _beforeHistory = _cursor;
        Open(Page.History);
    }

    private string Form(int opponent)
    {
        string marks = "";
        for (int i = 0; i < Run.Count; i++)
        {
            var game = Run.Game(i);
            if (!game.Cup && game.Opponent == opponent) marks += game.Goals > game.Against ? "+" : "-";
        }
        return marks.PadRight(3, '·');
    }

    private void Weather()
    {
        var f = Run.Forecast(_opponent);
        var weather = new MatchConfig(humidity: f.Wetness * 20, surface: f.Surface, rain: f.Rain, wind: f.Wind,
            tornado: f.Tornado, lightning: f.Lightning);
        var screen = new ForecastScreen(Text, weather, Run.HalfTime ? 2 : 1, f.Wetness, 0);
        screen.Closed += () => Open(Page.Locker, 5);
        _detail = screen;
        Open(Page.Weather);
    }

    private void Music()
    {
        var music = new MusicScreen(Text, ExtraMusic, 0, RememberMusic);
        music.Preview += tune => Preview?.Invoke(tune);
        Preview?.Invoke(music.Current);
        music.Closed += () => { Preview?.Invoke(null); Open(Page.Locker, 6); };
        music.Chosen += song =>
        {
            _tune = song.Tune;
            Track = song.Track?.Id ?? "";
            Preview?.Invoke(null);
            Open(Page.Locker, 6);
        };
        _detail = music;
        Open(Page.Music);
    }

    private const int PageSize = 9;
    private int HistoryPages => Math.Max(1, (Run.Count + PageSize - 1) / PageSize);

    private void HandleSeason(int dx, int dy, bool back, bool choose, bool start, byte pressed)
    {
        switch (Current)
        {
            case Page.Setup:
                if (back) Open(Page.Home);
                else if (dy != 0) _cursor = (_cursor + dy + 3) % 3;
                else if (start || choose && _cursor == 2)
                {
                    Career = new ClassicCareer(_rom, _difficulty, _humans);
                    for (int i = 0; i < _awards.Length; i++) _awards[i] = Run.Award(i);
                    _tune = 0;
                    Track = "";
                    Checkpoint(Page.League);
                }
                else if (dx != 0 || choose)
                {
                    if (_cursor == 0) _humans = 3 - _humans;
                    if (_cursor == 1) _difficulty = (_difficulty + (dx < 0 ? 2 : 1)) % 3;
                }
                break;
            case Page.History:
                if (back || choose || (pressed & PadBits.Select) != 0) Open(_previousPage, _beforeHistory);
                else if (dx != 0 || dy != 0) _cursor = (_cursor + HistoryPages + (dx != 0 ? dx : dy)) % HistoryPages;
                break;
            case Page.Draw:
                if ((pressed & PadBits.Select) != 0) History();
                else if (back || choose && Run.End != CareerEnd.None)
                    Open(Run.End == CareerEnd.None ? Page.Home : Page.Ending);
                else if (choose) Locker(Run.NextOpponent);
                break;
            case Page.Ending:
                if (back) Open(Page.Home);
                else if (dy != 0)
                {
                    int count = Run.Cup ? 3 : 2;
                    _cursor = (_cursor + dy + count) % count;
                }
                else if (choose && _cursor == 0) History();
                else if (choose && Run.Cup && _cursor == 1) Open(Page.Draw);
                else if (choose) Open(Page.Home);
                break;
        }
    }

    private void PaintSeason(UiCanvas c, Action<int, int, string> option)
    {
        if (Current == Page.Setup)
        {
            c.Centred(40, T("team"), Blue);
            option(66, 0, T("mode." + _humans));
            option(92, 1, T("difficulty") + "  " + T("level." + _difficulty));
            c.Centred(120, T("pads." + _humans), Blue);
            option(158, 2, T("begin"));
            c.Centred(199, T("adjust"), White);
            return;
        }
        if (Current == Page.Draw) { PaintDraw(c); return; }

        int won = 0, goals = 0, against = 0;
        for (int i = 0; i < Run.Count; i++)
        {
            var g = Run.Game(i);
            if (g.Goals > g.Against) won++;
            goals += g.Goals;
            against += g.Against;
        }
        string totals = $"{T("wins")} {won}    {T("losses")} {Run.Count - won}";
        if (Current == Page.Ending)
        {
            c.Centred(36, T(Run.End.ToString().ToLowerInvariant()), Gold);
            if (Run.End == CareerEnd.Champion)
            {
                for (int i = 0; i < 6; i++)
                {
                    int p = Run.Player(i);
                    c.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0, 48 + i * 32, 85, p / 6, p % 6,
                        Kit: T358SpriteImage.MenuKits[0]));
                }
            }
            else c.Centred(66, Run.Cup ? T("round" + Run.CupRound) : T("league"), White);
            c.Centred(96, totals, Blue);
            c.Centred(113, $"{T("goals")} {goals}:{against}    {T("points")} {Run.Points}", White);
            c.Dots(12, 244, 134, UiColors.Other);
            option(150, 0, T("history"));
            if (Run.Cup) option(171, 1, T("draw"));
            option(192, Run.Cup ? 2 : 1, T("back"));
            return;
        }

        c.Centred(34, totals, Blue);
        if (Run.Count == 0) c.Centred(100, T("empty"), White);
        for (int i = 0; i < PageSize; i++)
        {
            int index = Run.Count - 1 - _cursor * PageSize - i;
            if (index < 0) break;
            var g = Run.Game(index);
            int y = 55 + i * 14;
            c.Text(14, y, $"{index + 1,2}", Blue);
            c.Text(44, y, Rival(g.Opponent), White);
            c.Text(147, y, $"{g.Goals,2}:{g.Against}", g.Goals > g.Against ? Gold : UiColors.Used);
            c.Text(202, y, g.Cup ? T("knockout") : g.Goals > g.Against ? "+" + _awards[g.Opponent] : "0", Blue);
        }
        c.Centred(189, $"{_cursor + 1} / {HistoryPages}", White);
        c.Centred(207, T(HistoryPages > 1 ? "pages" : "return"), Blue);
    }

    private void PaintDraw(UiCanvas c)
    {
        string TeamName(int id) => id < 0 ? "?" : id == 0 ? T("team") : Text["team." + id];
        // Same sources as the five matches in 05:B501. Only expose winners already drawn.
        var pairs = new[] { (4, 5, 0), (1, 2, 1), (3, 6, 1), (7, 8, 2), (0, 9, 3) };
        int y = 35;
        for (int i = 0; i < pairs.Length; i++)
        {
            var (left, right, round) = pairs[i];
            if (i != 2)
            {
                c.Centred(y, T("round" + round), Blue);
                y += 14;
            }
            int a = Run.BracketTeam(left), b = Run.BracketTeam(right);
            bool mine = a == 0 || b == 0;
            byte colour = mine && round == Run.CupRound ? Gold : White;
            c.Centred(y, TeamName(a) + " — " + TeamName(b), colour);
            y += 19;
        }
        if (Run.End == CareerEnd.None)
        {
            int x = c.Centred(184, Text["locker.title"], Gold);
            c.Marker(x - 9, 184);
        }
        else c.Centred(184, T(Run.End.ToString().ToLowerInvariant()), Gold);
        c.Centred(205, T("records"), Blue);
    }
}
