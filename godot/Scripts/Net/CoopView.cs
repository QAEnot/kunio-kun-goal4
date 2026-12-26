using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

public partial class CoopView : UiScreenView
{
    internal Action? OpenSeason { get; init; }
    internal Action? ContinueMatch { get; init; }
    internal bool InBreak { get; init; }

    protected override UiScreen CreateScreen(ClientSettings settings) =>
        new CoopScreen(ClientText.For(settings), (InBreak ? NetSession.Client : NetSession.Acting)!, this);
}

// Only the cursor and the page are local. Changes always come back via LobbyState.
internal sealed class CoopScreen : UiScreen
{
    private enum Page { Pitch, Transfer, Team, Profile, Gift, Phone, Journal, Reply, Bench, Swap, Plan, History, Totals, Saves, Confirm }
    private readonly NetClient _client;
    private readonly CoopView _view;
    private LobbyState Lobby => _client.Lobby!;
    private CareerState State => Lobby.Career!;
    private int Me => _client.PlayerId;
    private bool Captain => NetWaiting.IsCaptain(_client, Lobby);
    private int Own => Lobby.Draft.Place(Me).Position;
    private CareerBook _book = null!;
    private ClassicCareer Run => _book.Season;
    private ReadOnlyMemory<byte> _checkpoint;
    private string[] _totals = Array.Empty<string>();
    private Page _page;
    private int _row = 6, _player, _target, _picked = -1, _before, _menu, _shape;
    private byte _plan;
    private CareerEvent? _reply;
    private CareerAction? _pending;
    private long _until;
    private string? _error;
    private List<(CareerBook Book, byte[] Bytes, bool Backup)> _files = new();
    private const byte White = UiColors.Text, Gold = UiColors.Tab, Blue = UiColors.Other;
    private string T(string key) => Text["coop." + key];
    private string C(string key) => Text["career." + key];
    private string Player(int p) => Text[T358Names.Id(p / 6, p % 6)];
    private string User(int id) => id == 0 ? T("ai") : _client.Players?.Entries.FirstOrDefault(e => e.PlayerId == id).Name ?? "#" + id;
    private static string Short(string name, int length) => name.Length <= length ? name : name[..length];
    private bool Offered => State.OfferedTo == Me || State.OfferedBy == Me;

    public CoopScreen(Strings text, NetClient client, CoopView view) : base(text)
    {
        _client = client;
        _view = view;
        Refresh();
        Init();
    }

    private sealed class Body(CoopScreen screen) : UiElement
    {
        public override void Draw(UiCanvas canvas, bool focused) => screen.Paint(canvas);
    }
    protected override void Build() => Elements.Add(new Body(this));

    private void Refresh()
    {
        if (_pending != null && NetSession.Now >= _until)
        {
            _pending = null;
            Error("retry");
        }
        if (_checkpoint.Span.SequenceEqual(State.Checkpoint.Span)) return;
        _checkpoint = State.Checkpoint;
        var book = CareerBook.Decode(KunioSession.Prg!, _checkpoint.Span);
        if (_book != null && book.Id != _book.Id) Open(Page.Pitch, 6);
        _book = book;
        _totals = Enumerable.Range(0, Run.Count).SelectMany(i => book.Game(i)).Where(p => p.Name != "")
            .GroupBy(p => p.Name).OrderByDescending(g => g.Sum(p => p.Goals)).ThenByDescending(g => g.Sum(p => p.Assists))
            .Select(g => $"{Short(g.Key, 10),-10}{g.Count(),3}{g.Sum(p => p.Goals),5}{g.Sum(p => p.Shots),5}{g.Sum(p => p.Assists),5}")
            .ToArray();
        if (_pending is { } action && State.Events.LastOrDefault() is { } entry && entry.Actor == Me && entry.Action == action)
        {
            _reply = entry;
            _pending = null;
            Open(Page.Reply);
        }
        if (_page == Page.Swap) _picked = -1;
    }

    private void Error(string id) { _error = T(id); _until = NetSession.Now + 1800; }
    private void Open(Page next, int row = 0) { _page = next; _row = row; _error = null; }
    private void Send(CareerAction action, params byte[] args) =>
        _client.Edit(MenuEditKind.Career, [(byte)action, .. args]);

    private void Meet(CareerAction action, params byte[] args)
    {
        _pending = action;
        _until = NetSession.Now + 3000;
        _before = action == CareerAction.Call ? Enumerable.Range(0, 12).Sum(Run.Mood) : Run.Mood(_player);
        Send(action, args);
    }

    private void Step(int delta, int count) => _row = (_row + count + delta) % count;
    private bool Restricted(int index) => index is 2 or 3 or 4 && !Captain || index is 0 or 1 && Own < 0;
    private string[] Menu => [T("social"), T("bench"), C("phone"), T("change"), T("plan"), T("log"), C("history"), T("totals")];

    protected override bool Handle(int pad, byte pressed)
    {
        if (_client.Lobby?.Career == null) return true;
        Refresh();
        bool back = (pressed & PadBits.B) != 0, ok = (pressed & (PadBits.A | PadBits.Start)) != 0;
        int dx = (pressed & PadBits.Left) != 0 ? -1 : (pressed & PadBits.Right) != 0 ? 1 : 0;
        int dy = (pressed & PadBits.Up) != 0 ? -1 : (pressed & PadBits.Down) != 0 ? 1 : 0;
        int d = dy != 0 ? dy : dx;
        if (Offered)
        {
            if (back) Send(CareerAction.Decline);
            else if (ok && State.OfferedTo == Me) Send(CareerAction.Accept);
            return true;
        }
        if (_pending != null) return true;
        switch (_page)
        {
            case Page.Pitch:
                if (back) _row = 6;
                else if (d != 0) Step(d, _view.InBreak ? 7 : 10);
                else if (ok) PitchAction();
                else if (!_view.InBreak && (pressed & PadBits.Select) != 0) _view.OpenSeason?.Invoke();
                break;
            case Page.Transfer:
                if (ok) Send(CareerAction.Position, (byte)_target);
                if (ok || back) Open(Page.Pitch, _target);
                break;
            case Page.Team:
                if (back) Open(Page.Pitch, 7);
                else if (d != 0) Step(d, Menu.Length);
                else if (ok && !Restricted(_row))
                {
                    _menu = _row;
                    _picked = -1;
                    _player = Run.Player(Math.Max(0, Own));
                    _shape = (int)Run.Shape;
                    _plan = Run.Plan;
                    Open(_row switch { 0 => Page.Profile, 1 => Page.Bench, 2 => Page.Phone, 3 => Page.Swap,
                        4 => Page.Plan, 5 => Page.Journal, 6 => Page.History, _ => Page.Totals });
                }
                break;
            case Page.Profile:
                if (back) Open(Page.Team);
                else if (dy != 0) Step(dy, 2);
                else if (dx != 0) _player = Run.Player((Array.IndexOf(Run.Save().Order, (byte)_player) + 12 + dx) % 12);
                else if (ok && _row == 0) Meet(CareerAction.Talk, (byte)_player);
                else if (ok) Open(Page.Gift, Run.FirstItem);
                break;
            case Page.Gift:
                if (back) Open(Page.Profile, 1);
                else if (d != 0) Step(d, 12);
                else if (ok && _row >= Run.FirstItem) Meet(CareerAction.Give, (byte)_player, (byte)_row);
                break;
            case Page.Phone:
                if (back) Open(Page.Team, _menu);
                else if (d != 0) Step(d, 4);
                else if (ok && Captain) Meet(CareerAction.Call, (byte)_row);
                break;
            case Page.Reply:
                if (back || ok)
                {
                    if (_reply!.Action == CareerAction.Call) Open(Page.Phone, _reply.A);
                    else Open(Page.Profile, _reply.Action == CareerAction.Give ? 1 : 0);
                }
                break;
            case Page.Bench:
            case Page.Swap:
                if (back && _picked >= 0) _picked = -1;
                else if (back) Open(Page.Team, _menu);
                else if (d != 0) Step(d, _page == Page.Bench ? 6 : 12);
                else if (ok && _page == Page.Bench) { Send(CareerAction.Favorite, (byte)(_row + 6)); Open(Page.Pitch, 7); }
                else if (ok && _picked < 0) _picked = _row;
                else if (ok) { Send(CareerAction.Swap, (byte)_picked, (byte)_row); _picked = -1; }
                break;
            case Page.Plan:
                if (back) Open(Page.Team, _menu);
                else if (dy != 0) Step(dy, 5);
                else if (dx != 0 && _row == 0) _shape = (_shape + 3 + dx) % 3;
                else if (dx != 0)
                {
                    int shift = 2 * (_row - 1);
                    int value = ((_plan >> shift & 3) + dx + 3) % 3;
                    _plan = (byte)((_plan & ~(3 << shift)) | value << shift);
                }
                else if (ok) { Send(CareerAction.Tactics, (byte)_shape, _plan); Open(Page.Pitch, 7); }
                break;
            case Page.Totals:
                if (back || ok) Open(Page.Team, _menu);
                else Step(d, Math.Max(1, (_totals.Length + 7) / 8));
                break;
            case Page.History:
            case Page.Journal:
                if (back || ok) Open(Page.Team, _menu);
                else Step(d, Math.Max(1, _page == Page.History ? Run.Count : State.Events.Length));
                break;
            case Page.Saves:
                if (back) Open(Page.Pitch, 9);
                else if (d != 0) Step(d, 1 + _files.Count);
                else if (ok && !Captain) Error("only");
                else if (ok && _row > 0 && Lobby.Series.Games > 0) Error("manual");
                else if (ok && (_row == 0 || _files[_row - 1].Book.Season.End == CareerEnd.None)) Open(Page.Confirm, _row);
                break;
            case Page.Confirm:
                if (back) Open(Page.Saves, _row);
                else if (ok)
                {
                    if (_row == 0) Send(CareerAction.New);
                    else Send(CareerAction.Load, _files[_row - 1].Bytes);
                    Open(Page.Pitch, 6);
                }
                break;
        }
        return true;
    }

    internal override bool CanDrop(Slot from, Slot to)
    {
        if (_client.Lobby?.Career == null || _client.IsSpectator || !_client.SameGameplay ||
            _pending != null || State.OfferedBy != 0 || !_checkpoint.Span.SequenceEqual(State.Checkpoint.Span)) return false;
        if (_page == Page.Pitch)
        {
            if (from.Area != Area.Field || from.Id != Me || from.Index != Own || to.Area != Area.Field ||
                to.Index < 0 || to.Index == Own || Lobby.Draft.At(0, to.Index) != to.Id) return false;
            if (_view.InBreak && (Own < 0 || !Lobby.Slots.Any(s => s.PlayerId == Lobby.Draft.At(0, 0) && !s.Ready))) return false;
            return to.Id != 0 || Own != 0 && !_view.InBreak;
        }
        if (_view.InBreak || Own < 0) return false;
        return _page switch
        {
            Page.Swap => Captain && from.Area == Area.Squad && to.Area == Area.Squad && from.Index != to.Index,
            Page.Bench => from.Area == Area.Bench && to.Area == Area.Favorite && to.Index == Own ||
                          from.Area == Area.Favorite && from.Index == Own && to.Area == Area.Bench,
            Page.Gift => from.Area == Area.Gift && from.Index >= Run.FirstItem && to.Area == Area.Recipient,
            _ => false
        };
    }

    internal override void Drop(Slot from, Slot to)
    {
        if (_page == Page.Swap) _picked = from.Index;
        _row = from.Area is Area.Bench or Area.Gift ? from.Index : to.Index;
        // PitchAction retains the captaincy prompt and the other player's consent.
        Command(PadBits.A);
    }

    private void PitchAction()
    {
        if (_row < 6)
        {
            if (_row == Own || _client.IsSpectator) return;
            if (State.OfferedBy != 0) { Error("busy"); return; }
            if (Lobby.Draft.At(0, _row) == 0 && (Own == 0 || _view.InBreak)) { Error("need"); return; }
            if (_row == 0 || Own == 0) { _target = _row; Open(Page.Transfer); }
            else Send(CareerAction.Position, (byte)_row);
        }
        else if (_row == 6 && State.OfferedBy != 0) Error("busy");
        else if (_row == 6 && _view.InBreak) { if (Captain) _view.ContinueMatch?.Invoke(); }
        else if (_row == 6 && Own >= 0) _client.Request(Lobby.Slots[_client.HumanNumber - 1].Ready ? LobbyAction.NotReady : LobbyAction.Ready);
        else if (_row == 7) Open(Page.Team);
        else if (_row == 8) _view.OpenSeason?.Invoke();
        else if (_row == 9) { _files = NetSession.Careers?.List() ?? new(); Open(Page.Saves); }
    }

    private void PickRow(int row, int x, int y, int width, int height)
    {
        Hit(x, y, width, height, (click, _) =>
        {
            _row = row;
            if (click) Command(PadBits.A);
        });
    }

    private void Paint(UiCanvas c)
    {
        if (_client.Lobby?.Career == null) return;
        Refresh();
        void Line(int y, string label, byte color = White) => c.Centred(y, Short(label, 30), color);
        void Choice(int i, int y, string label, bool disabled = false)
        {
            if (!disabled) PickRow(i, 10, y - 2, 236, 12);
            if (_row == i) c.Marker(10, y);
            c.Text(23, y, Short(label, 28), disabled ? UiColors.Dim : _row == i ? Gold : White);
        }
        void Note(string label) => Line(205, _error != null && NetSession.Now < _until ? _error : label, Blue);
        void Figure(int x, int y, int p) => c.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0,
            x, y, p / 6, p % 6, Kit: T358SpriteImage.MenuKits[0]));

        if (Offered || _page == Page.Transfer)
        {
            int from = Offered ? State.OfferedBy : Me;
            int to = Offered ? State.OfferedTo : Lobby.Draft.At(0, _target);
            int a = Lobby.Draft.Place(from).Position;
            int b = Offered ? State.OfferPosition : _target;
            Line(29, T("swap"), Gold);
            if (a >= 0) Figure(62, 91, Run.Player(a));
            Figure(190, 91, Run.Player(b));
            Line(72, " / ", Blue);
            Line(106, Short(User(from), 12) + " / " + Short(User(to), 12));
            Line(126, (a < 0 ? C("bench") : "#" + (a + 1)) + "  /  #" + (b + 1), Blue);
            if (a == 0 || b == 0) Line(156, T("transfer"), Gold);
            Note(T(State.OfferedBy == Me ? "sent" : "confirm"));
            return;
        }

        if (_page == Page.Pitch)
        {
            Line(17, _view.InBreak ? T("break") : C("team") + " - " + Text["team." + State.Rival], Gold);
            c.Fill(6, 32, 244, 108, 0x0B);
            c.Frame(8, 34, 240, 104, 0x1A);
            c.Fill(127, 34, 1, 103, 0x2A);
            c.Frame(8, 62, 34, 48, 0x2A);
            c.Frame(214, 62, 34, 48, 0x2A);
            var roles = TacticsScreen.Roles[(int)Run.Shape];
            for (int i = 0; i < 6; i++)
            {
                int id = Lobby.Draft.At(0, i), role = roles[i], first = Array.IndexOf(roles, role);
                int x = 37 + 60 * role, y = first == Array.LastIndexOf(roles, role) ? 92 : first == i ? 69 : 117;
                bool ready = id > 0 && Lobby.Slots.Any(slot => slot.PlayerId == id && slot.Ready);
                SlotAt(Area.Field, i, id, User(id), x - 28, y - 27, 57, 48);
                if (!_client.IsSpectator) PickRow(i, x - 28, y - 27, 57, 48);
                if (_row == i) c.Frame(x - 28, y - 27, 57, 48, Gold);
                Figure(x, y, Run.Player(i));
                c.Text(x - 25, y - 24, (i + 1).ToString(), i == 0 ? Gold : White);
                if (ready) c.Text(x + 14, y - 24, "+", Gold);
                string name = Short(User(id), 6);
                c.Text(x - UiCanvas.Measure(name) / 2, y + 3, name, id == Me ? UiColors.Picked : id == 0 ? Blue : White);
                if (id > 0)
                {
                    int ms = _client.PingMs(id);
                    string ping = ms < 0 ? "-" : ms + Text["net.ping.unit"];
                    c.Text(x - UiCanvas.Measure(ping) / 2, y + 12, ping, Gold);
                }
            }
            int pick = _row < 6 ? _row : Math.Max(0, Own);
            string roleName = Text[TacticsScreen.RoleNames[roles[pick]]];
            if (Own < 0 && !_client.IsSpectator && Lobby.Draft.List.Contains((byte)Me))
            {
                SlotAt(Area.Field, -1, Me, User(Me), 9, 141, 238, 17);
                Line(147, C("bench") + "  " + User(Me), UiColors.Picked);
            }
            else Line(147, $"#{pick + 1} {roleName}  {Player(Run.Player(pick))}  " + (pick == 0 ? T("captain") : ""), White);
            if (_view.InBreak)
                Line(177, Captain ? "A  " + C("resume") : T("wait"), Gold);
            else
            {
                bool ready = _client.HumanNumber > 0 && Lobby.Slots[_client.HumanNumber - 1].Ready;
                string[] buttons = [T(ready ? "undo" : "ready"), T("locker"), T("season"), T("saves")];
                for (int i = 0; i < 4; i++)
                {
                    int x = 11 + i % 2 * 120, y = 163 + i / 2 * 19;
                    PickRow(6 + i, x, y - 4, 114, 16);
                    if (_row == 6 + i) c.Frame(x, y - 4, 114, 16, Gold);
                    c.Text(x + 57 - UiCanvas.Measure(buttons[i]) / 2, y, buttons[i], _row == 6 + i ? Gold : White);
                }
            }
            Note(NetSession.Careers?.Failed == true ? C("error") : _row < 6 ?
                T(_row == Own ? "self" : Lobby.Draft.At(0, pick) != 0 ? "offer" : "move") :
                _row == 6 && !_view.InBreak ? T("ready_hint") :
                _view.InBreak || Own < 0 ? T("choose") : T("seat") + "  " + (Own + 1) + "   " + User(Me));
            return;
        }

        Line(17, _page is Page.Profile or Page.Gift ? Player(_player) + "   " + C("mood") + " " + Run.Mood(_player) :
            _page is Page.Saves or Page.Confirm ? T("archive") : _page == Page.Team ? C("lineup") : Menu[_menu], Gold);
        c.Dots(10, 245, 32, Blue);
        switch (_page)
        {
            case Page.Team:
                var menu = Menu;
                for (int i = 0; i < menu.Length; i++) Choice(i, 43 + i * 20, menu[i], Restricted(i));
                Note(Restricted(_row) ? T("only") : T("choose"));
                break;
            case Page.Profile:
                var card = PlayerCards.Read(KunioSession.Prg!, _player / 6, _player % 6);
                Figure(42, 87, _player);
                c.Text(78, 51, $"HP {card.Hp} + {Run.BonusHp(_player)}", White);
                c.Text(78, 68, C("power") + " " + card.Strength, White);
                c.Text(78, 85, C("speed") + " " + card.SpeedLetter, White);
                int y = 105;
                for (int i = 0; i <= 4; i++)
                    if (Run.Equipped(_player, (CareerItem)i)) { Line(y, C("item." + i), Blue); y += 12; }
                Choice(0, 153, C("talk"));
                Choice(1, 175, T("gifts"));
                Note(C("cycle"));
                break;
            case Page.Gift:
                SlotAt(Area.Recipient, 0, _player, Player(_player), 9, 9, 238, 21);
                for (int i = 0; i < 12; i++)
                {
                    SlotAt(Area.Gift, i, i, C("item." + i), 10, 40 + i * 12, 236, 12);
                    Choice(i, 42 + i * 12, C("item." + i), i < Run.FirstItem);
                    string mark = i < Run.FirstItem ? (4 - i) * 4 + "+" : Run.Equipped(_player, (CareerItem)i) ? "+" : "";
                    c.Text(214, 42 + i * 12, mark, Blue);
                }
                Line(188, _row < Run.FirstItem ? C("locked") : _row < 4 ? C("effect." + _row) :
                    C("reaction." + Run.Preference(_player, (CareerItem)_row)));
                Note(C("give"));
                break;
            case Page.Phone:
                for (int i = 0; i < 4; i++) Choice(i, 58 + i * 28, C("number." + i));
                Note(C("dial"));
                break;
            case Page.Bench:
            case Page.Swap:
                bool bench = _page == Page.Bench;
                if (bench && Own >= 0)
                {
                    SlotAt(Area.Favorite, Own, Run.Player(Own), Player(Run.Player(Own)), 9, 174, 238, 20);
                    Line(179, Text["drag.field"] + "  " + Player(Run.Player(Own)), UiColors.Picked);
                }
                for (int i = 0; i < (bench ? 6 : 12); i++)
                {
                    int seat = bench ? i + 6 : i;
                    int p = Run.Player(seat);
                    SlotAt(bench ? Area.Bench : Area.Squad, i, p, Player(p), 10, 41 + i * (bench ? 23 : 13), 236, bench ? 17 : 13);
                    Choice(i, 43 + i * (bench ? 23 : 13), (_picked == i ? "+ " : "") +
                        (seat >= 6 ? C("bench") : "#" + (seat + 1)) + "  " + Player(p));
                    c.Text(211, 43 + i * (bench ? 23 : 13), Run.Mood(p).ToString(), Blue);
                }
                Note(bench ? T("choose") : C("swap"));
                break;
            case Page.Plan:
                Choice(0, 55, TacticsScreen.FormationNames[_shape]);
                for (int i = 0; i < 4; i++)
                {
                    string[] ids = TacticsScreen.PlanRows[i];
                    Choice(i + 1, 82 + i * 26, Text[ids[0]]);
                    string value = Text[ids[1 + ((_plan >> (2 * i)) & 3)]];
                    c.Text(240 - UiCanvas.Measure(value), 82 + i * 26, value, Blue);
                }
                Note(C("apply"));
                break;
            case Page.Reply:
            case Page.Journal:
                bool journal = _page == Page.Journal;
                if (journal && State.Events.Length == 0) { Line(98, T("empty")); break; }
                var e = journal ? State.Events[^(1 + _row % State.Events.Length)] : _reply!;
                Line(47, e.Name, Blue);
                if (e.Action == CareerAction.Call)
                {
                    Line(67, C("number." + e.A), Gold);
                    if (e.A == 1)
                    {
                        Line(93, C(Run.Qualified ? "through" : "needed"));
                        Line(112, Text.Format("net.career.standings", Run.Wins, 16, Run.Points, 70));
                    }
                    else if (e.A == 2)
                    {
                        for (int i = Run.FirstItem; i <= 4; i++)
                            Line(88 + 14 * i, C("item." + i) + " " + C("effect." + i));
                    }
                    else Line(98, C("tip." + (e.A == 0 ? e.Reply & 3 : 4 + (e.Reply & 1))));
                    if (!journal) Line(174, Text.Format("coop.delta", _before, Enumerable.Range(0, 12).Sum(Run.Mood)), Gold);
                }
                else if (e.Action is CareerAction.Talk or CareerAction.Give)
                {
                    Line(71, Player(e.A), Gold);
                    Line(103, e.Action == CareerAction.Talk ? C("ask." + e.Question) : C("item." + e.B));
                    if (e.Action == CareerAction.Talk) Line(129, C("reply." + e.Reply));
                    if (!journal) Line(164, Text.Format("coop.delta", _before, Run.Mood(e.A)), Gold);
                }
                else Line(101, e.Action switch { CareerAction.Swap => T("change"), CareerAction.Tactics => T("plan"),
                    CareerAction.Favorite => T("bench"), _ => C("rival") });
                Note(journal ? T("more") : C("next"));
                break;
            case Page.Totals:
                if (_totals.Length == 0) { Line(98, T("empty")); break; }
                Line(43, T("totals_header"), Blue);
                for (int i = 0; i < 8 && 8 * _row + i < _totals.Length; i++)
                    Line(63 + 16 * i, _totals[8 * _row + i]);
                Note(T("more"));
                break;
            case Page.History:
                if (Run.Count == 0) { Line(98, T("empty")); break; }
                int index = Run.Count - 1 - _row % Run.Count;
                var game = Run.Game(index);
                Line(48, $"#{index + 1}  {game.Goals} - {game.Against}  " + Text["team." + Run.Team(game.Opponent)]);
                Line(70, T("stats"), Blue);
                int row = 0;
                foreach (var member in _book.Game(index))
                    if (member.Name != "") Line(91 + row++ * 16,
                        $"{Short(member.Name, 11),-12}{member.Goals,4}{member.Shots,5}{member.Assists,5}");
                Note(T("more"));
                break;
            case Page.Saves:
                Choice(0, 45, C("new"), !Captain);
                int firstFile = Math.Max(0, _row - 6);
                for (int i = firstFile; i < Math.Min(firstFile + 6, _files.Count); i++)
                {
                    var (book, _, backup) = _files[i];
                    string date = DateTimeOffset.FromUnixTimeSeconds(book.Created).ToLocalTime().ToString("dd.MM HH:mm");
                    Choice(i + 1, 70 + (i - firstFile) * 18, $"{date}  #{book.Season.Count}  {book.Season.Points}  " +
                        (backup ? "B" : book.Id.ToString("N")[..4]), book.Season.End != CareerEnd.None);
                }
                if (_row > 0) Line(185, _files[_row - 1].Backup ? T("copy") : C("history"), Gold);
                Note(!Captain ? T("only") : Lobby.Series.Games > 0 ? T("manual") : T("choose"));
                break;
            case Page.Confirm:
                Line(92, T(_row == 0 ? "fresh" : "restore"));
                Note(T("confirm"));
                break;
        }
    }
}
