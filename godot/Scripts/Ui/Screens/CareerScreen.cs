using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

internal sealed partial class CareerScreen : UiScreen
{
    internal enum Page { Home, Confirm, Setup, League, History, Draw, Ending, Locker, Weather, Music, Squad, Talk, Reply, Profile, Gifts, Given, Phone, Call, Tactics, Result, SaveError }
    internal Page Current { get; private set; }
    internal ClassicCareer? Career { get; private set; }
    private readonly ClassicPrgRom _rom;
    private readonly int[] _awards = new int[ClassicCareer.TeamsCount];
    private readonly Func<ClassicCareer, bool> _save;
    private readonly bool _badSave;
    private int _cursor, _opponent, _picked = -1;
    private Page _retry;
    private bool _canContinue;
    public event Action? Exit;
    public event Action<byte[]>? Kickoff;

    public CareerScreen(Strings text, ClassicPrgRom rom, ClassicCareer? career, bool returning, bool badSave,
        Func<ClassicCareer, bool> save) : base(text)
    {
        _rom = rom;
        _save = save;
        if (career != null)
            for (int i = 0; i < _awards.Length; i++) _awards[i] = career.Award(i);
        _badSave = badSave;
        Career = career;
        _canContinue = career != null;
        if (returning && career != null)
        {
            if (career.HalfTime) Locker(career.Playing);
            else Checkpoint(Page.Result);
        }
        Init();
    }

    private ClassicCareer Run => Career!;
    private string T(string key) => Text["career." + key];
    private string Rival(int i) => Text["team." + Run.Team(i)];
    protected override void Build() => Elements.Add(new Body(this));

    private void Open(Page page, int cursor = 0)
    {
        Current = page;
        _cursor = cursor;
        _picked = -1;
    }

    private void Locker(int opponent)
    {
        if (_opponent != opponent) { _tune = 0; Track = ""; }
        Run.EnterLocker(opponent);
        _opponent = opponent;
        Open(Page.Locker);
    }

    private void Standings()
    {
        if (Run.End != CareerEnd.None) Open(Page.Ending);
        else if (Run.Cup) Open(Page.Draw);
        else Open(Page.League, Run.Qualified ? 12 : 0);
    }

    private void Checkpoint(Page target)
    {
        _retry = target;
        if (!_save(Run)) { Open(Page.SaveError); return; }
        _canContinue = true;
        if (target == Page.Result) Open(Page.Result);
        else Standings();
    }

    private void NewCareer()
    {
        _difficulty = 1;
        _humans = 1;
        Open(Page.Setup, 2);
    }

    protected override bool Handle(int pad, byte pressed)
    {
        bool back = (pressed & PadBits.B) != 0, start = (pressed & PadBits.Start) != 0;
        bool choose = start || (pressed & PadBits.A) != 0;
        int dy = (pressed & PadBits.Up) != 0 ? -1 : (pressed & PadBits.Down) != 0 ? 1 : 0;
        int dx = (pressed & PadBits.Left) != 0 ? -1 : (pressed & PadBits.Right) != 0 ? 1 : 0;
        if (Current == Page.Music || Current == Page.Weather)
        {
            var detail = _detail!;
            detail.Update(new byte[] { pressed, 0, 0, 0 });
            detail.Update(new byte[4]);
            return true;
        }
        if (Current is Page.Setup or Page.Draw or Page.History or Page.Ending)
        {
            HandleSeason(dx, dy, back, choose, start, pressed);
            return true;
        }
        switch (Current)
        {
            case Page.Home:
                if (back) Exit?.Invoke();
                else if (dy != 0 && _canContinue) _cursor ^= 1;
                else if (choose)
                {
                    if (_canContinue && _cursor == 0) Standings();
                    else if (_canContinue || _badSave) Open(Page.Confirm);
                    else NewCareer();
                }
                break;
            case Page.Confirm:
                if (back || choose && _cursor == 0) Open(Page.Home);
                else if (dy != 0) _cursor ^= 1;
                else if (choose) NewCareer();
                break;
            case Page.SaveError:
                if (back) Exit?.Invoke();
                else if (choose) RetrySave();
                break;
            case Page.Result:
                if (back) Open(Page.Home);
                else if ((pressed & PadBits.Select) != 0) History();
                else if (choose) Standings();
                break;
            case Page.League:
                int count = Run.Qualified ? 13 : 12;
                if (back) Open(Page.Home);
                else if ((pressed & PadBits.Select) != 0 || dx != 0) History();
                else if (dy != 0) _cursor = (_cursor + dy + count) % count;
                else if (choose && _cursor == 12) { Run.JoinCup(); Checkpoint(Page.Draw); }
                else if (choose && Run.Available(_cursor)) Locker(_cursor);
                break;
            default:
                HandleLocker(dx, dy, back, choose, start);
                break;
        }
        return true;
    }

    private sealed class Body(CareerScreen screen) : UiElement
    {
        public override void Draw(UiCanvas canvas, bool focused) => screen.Paint(canvas);
    }

    private const byte White = UiColors.Text, Gold = UiColors.Picked, Blue = UiColors.Tab;
    internal override UiScreen GestureOwner => Current is Page.Music or Page.Weather && _detail != null ? _detail : this;
    public override bool Pointer(int x, int y, bool click) => Current is Page.Music or Page.Weather && _detail != null
        ? _detail.Pointer(x, y, click) : base.Pointer(x, y, click);

    private void RowTarget(int index, int x, int y, int width, int height)
    {
        Hit(x, y, width, height, (click, _) =>
        {
            _cursor = index;
            if (click) Command(PadBits.A);
        });
    }

    private void Paint(UiCanvas c)
    {
        void Option(int y, int index, string title)
        {
            RowTarget(index, 10, y - 3, 236, 14);
            int x = c.Centred(y, title, _cursor == index ? Gold : White);
            if (_cursor == index) c.Marker(x - 9, y);
        }
        void Progress(int y) => c.Centred(y, $"{T("wins")} {Run.Wins}/{ClassicCareer.RequiredWins}   {T("points")} {Run.Points}/{ClassicCareer.RequiredPoints}", Gold);
        if (Current is Page.Music or Page.Weather)
        {
            if (_detail is MusicScreen music) music.Frame = Frame + 1;
            _detail!.Render(c);
            return;
        }
        string title = Current switch
        {
            Page.Setup => T("setup"),
            Page.Draw => T("cup"),
            Page.History => T("history"),
            Page.Ending => T("season"),
            Page.League => T("league"),
            Page.Locker => Run.HalfTime ? T("half") : Text["locker.title"],
            Page.Talk => T("meeting"),
            Page.Reply => T("talk"),
            Page.Profile => Text["stats.card"],
            Page.Gifts or Page.Given => T("gifts"),
            Page.Phone or Page.Call => T("phone"),
            Page.Tactics => Text["locker.tactics"],
            Page.Squad => T("lineup"),
            Page.Result => T("result"),
            _ => T("title")
        };
        c.Centred(10, title, White);
        c.Dots(12, 244, 24, UiColors.Other);
        switch (Current)
        {
            case Page.Setup:
            case Page.Draw:
            case Page.History:
            case Page.Ending:
                PaintSeason(c, Option);
                break;
            case Page.Home:
                c.Centred(37, T("team") + "   /   " + T("original"), Blue);
                c.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0, 124, 92, Kit: T358SpriteImage.MenuKits[0]));
                c.Objects.Add(new UiObject(T358SpriteImage.BallType, 0, 139, 93));
                if (_canContinue)
                {
                    Progress(104);
                    Option(134, 0, T(Run.End == CareerEnd.None ? "continue" : "season"));
                    Option(155, 1, T("new"));
                }
                else
                {
                    c.Centred(104, T(_badSave ? "bad" : "intro"), _badSave ? UiColors.Used : Gold);
                    Option(139, 0, T("new"));
                }
                c.Centred(185, _canContinue ? Mode(Run.Humans, Run.Difficulty) : T("solo"), White);
                c.Centred(203, T("auto"), Blue);
                break;
            case Page.Confirm:
                c.Centred(78, T("overwrite"), Gold);
                Option(118, 0, T("back"));
                Option(140, 1, T("yes"));
                break;
            case Page.SaveError:
                c.Centred(70, T("error"), UiColors.Used);
                Option(116, 0, T("retry"));
                c.Centred(152, "B — " + T("exit"), White);
                break;
            case Page.Result:
                var g = Run.Last!;
                c.Centred(49, T("team") + " — " + Rival(g.Opponent), White);
                c.Centred(76, $"{g.Goals} : {g.Against}", Gold);
                c.Centred(100, T(Run.End != CareerEnd.None ? Run.End.ToString().ToLowerInvariant() : g.Goals > g.Against ? "win" : "lost"), White);
                if (!g.Cup) Progress(128);
                else c.Centred(128, T("cup"), Gold);
                Option(168, 0, T(Run.End == CareerEnd.None ? "next" : "season"));
                c.Centred(202, T("saved"), Blue);
                break;
            case Page.League:
                Progress(32);
                c.Text(24, 49, T("rival"), Blue);
                c.Text(147, 49, T("played"), Blue);
                c.Text(210, 49, T("award"), Blue);
                for (int i = 0; i < 12; i++)
                {
                    int y = 63 + i * 11;
                    if (Run.Available(i)) RowTarget(i, 12, y - 1, 231, 11);
                    byte colour = !Run.Available(i) ? UiColors.Dim : _cursor == i ? Gold : White;
                    if (_cursor == i) c.Marker(13, y);
                    c.Text(24, y, Rival(i), colour);
                    c.Text(148, y, Form(i), colour);
                    c.Text(216, y, "+" + _awards[i], colour);
                }
                if (Run.Qualified) Option(196, 12, T("join"));
                else c.Centred(196, T("choose"), Blue);
                c.Centred(210, T("records"), White);
                break;
            default:
                PaintLocker(c, Option);
                break;
        }
    }
}
