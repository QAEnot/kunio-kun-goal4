using Kunio.Game.Core;
using System;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

internal sealed partial class CareerScreen
{
    internal long Frame { get; set; }
    private int _beforeTalk, _question, _line;
    private int? _retryCursor;
    // Field edits are staged together with the shape and plan until Apply.
    private readonly int[] _order = new int[6];
    private Formation _shape;

    internal override bool CanDrop(Slot from, Slot to) => Current switch
    {
        Page.Squad => from.Area == Area.Squad && to.Area == Area.Squad && from.Index != to.Index,
        Page.Tactics => from.Area == Area.Field && to.Area == Area.Field && from.Index != to.Index,
        Page.Gifts => from.Area == Area.Gift && from.Index >= Run.FirstItem && to.Area == Area.Recipient,
        _ => false
    };

    internal override void Drop(Slot from, Slot to)
    {
        if (Current == Page.Tactics)
        {
            (_order[from.Index], _order[to.Index]) = (_order[to.Index], _order[from.Index]);
            PlaySound(ChooseSound);
            return;
        }
        if (Current == Page.Squad) _picked = from.Index;
        _cursor = Current == Page.Squad ? to.Index : from.Index;
        Command(Input.PadBits.A);
    }
    private byte _plan;

    // Pre-match changes go into the existing slot. At half-time the live match owns the checkpoint.
    private void KeepChanges()
    {
        if (Run.HalfTime || _save(Run)) return;
        _retry = Current;
        _retryCursor = _cursor;
        Open(Page.SaveError);
    }

    private void RetrySave()
    {
        if (_retryCursor is not int cursor) { Checkpoint(_retry); return; }
        if (!_save(Run)) return;
        _retryCursor = null;
        Open(_retry, cursor);
    }

    private void HandleLocker(int dx, int dy, bool back, bool choose, bool start)
    {
        switch (Current)
        {
            case Page.Locker:
                if (back)
                {
                    if (Run.HalfTime) _cursor = 0;
                    else if (Run.Cup) Open(Page.Draw);
                    else Open(Page.League, _opponent);
                }
                else if (dy != 0) _cursor = (_cursor + dy + 8) % 8;
                else if (dx != 0) _cursor = (_cursor + 4) % 8;
                else if (start || choose && _cursor == 0)
                {
                    byte[] ram = Run.StartHalf(_opponent);
                    if (_tune != 0) new ClassicMatchEditor(ram).SetFieldTune(_tune);
                    Kickoff?.Invoke(ram);
                }
                else if (choose && _cursor == 1) Open(Page.Squad);
                else if (choose && _cursor == 2) Open(Page.Talk);
                else if (choose && _cursor == 4) Open(Page.Phone);
                else if (choose && _cursor == 5) Weather();
                else if (choose && _cursor == 6) Music();
                else if (choose && _cursor == 7) History();
                else if (choose)
                {
                    for (int i = 0; i < _order.Length; i++) _order[i] = Run.Player(i);
                    _shape = Run.Shape;
                    _plan = Run.Plan;
                    Open(Page.Tactics);
                }
                break;
            case Page.Squad:
            case Page.Talk:
                if (back && _picked >= 0) _picked = -1;
                else if (back || start) Open(Page.Locker, Current == Page.Squad ? 1 : 2);
                else if (dy != 0) _cursor = _cursor / 6 * 6 + (_cursor + dy + 6) % 6;
                else if (dx != 0) _cursor = (_cursor + 6) % 12;
                else if (choose && Current == Page.Talk)
                {
                    _slot = _cursor;
                    Open(Page.Profile);
                }
                else if (choose && _picked < 0) _picked = _cursor;
                else if (choose)
                {
                    Run.Swap(_picked, _cursor);
                    _picked = -1;
                    KeepChanges();
                }
                break;
            case Page.Reply:
                if (choose || back) Open(Page.Profile);
                break;
            case Page.Profile:
            case Page.Gifts:
            case Page.Given:
            case Page.Phone:
            case Page.Call:
                HandleMeeting(dx, dy, back, choose);
                break;
            case Page.Tactics:
                if (back) Open(Page.Locker, 3);
                else if (dy != 0) _cursor = (_cursor + dy + 5) % 5;
                else if (dx != 0 && _cursor == 0) _shape = (Formation)(((int)_shape + dx + 3) % 3);
                else if (dx != 0)
                {
                    int shift = 2 * (_cursor - 1);
                    int value = UiElement.Cycle((_plan >> shift) & 3, dx, 3);
                    _plan = (byte)((_plan & ~(3 << shift)) | (value << shift));
                }
                else if (choose)
                {
                    for (int i = 0; i < _order.Length; i++)
                    {
                        if (Run.Player(i) == _order[i]) continue;
                        for (int j = i + 1; j < _order.Length; j++)
                            if (Run.Player(j) == _order[i]) { Run.Swap(i, j); break; }
                    }
                    Run.SetTactics(_shape, _plan);
                    Open(Page.Locker, 3);
                    KeepChanges();
                }
                break;
        }
    }

    private string NameOf(int player)
    {
        string id = T358Names.Id(player / 6, player % 6);
        string name = Text[id];
        return name == id ? $"#{player + 1}" : name;
    }

    private string Role(int position) => position >= 6 ? T("bench") :
        Text[TacticsScreen.RoleNames[TacticsScreen.Roles[(int)Run.Shape][position]]];

    private void PaintLocker(UiCanvas c, Action<int, int, string> option)
    {
        if (Current == Page.Tactics) { PaintTactics(c); return; }
        if (Current == Page.Reply) { PaintReply(c); return; }
        if (Current is Page.Profile or Page.Gifts or Page.Given or Page.Phone or Page.Call)
        {
            PaintMeeting(c, option);
            return;
        }
        if (Current == Page.Locker)
        {
            var score = Run.HalfScore;
            string middle = Run.HalfTime ? $" {score.Japan}:{score.Rival} " : " — ";
            c.Centred(32, T("team") + middle + Rival(_opponent), Gold);
            LockerRoomScreen.DrawPitch(c, 54);
            int captain = Run.Player(0);
            c.Objects.Add(new UiObject(T358SpriteImage.MenuType, WaitingLayout.CoachFrame(Frame), 100, 114,
                Kit: T358SpriteImage.MenuKits[0]));
            c.Objects.Add(new UiObject(T358SpriteImage.MenuType, WaitingLayout.CaptainFrame(Frame), 60, 116,
                captain / 6, captain % 6, Kit: T358SpriteImage.MenuKits[0]));
            c.Frame(8, 131, 240, 70, Blue);
            string[] labels = { Text["locker.play"], Text["locker.players"], T("meeting"), Text["locker.tactics"],
                T("phone"), Text["locker.weather"], Text["locker.music"], T("history") };
            for (int i = 0; i < labels.Length; i++)
            {
                int x = i < 4 ? 28 : 144, y = 140 + i % 4 * 15;
                RowTarget(i, x - 10, y - 3, 114, 15);
                if (i == _cursor) c.Marker(x - 10, y);
                c.Text(x, y, labels[i], i == _cursor ? Gold : White);
            }
            string round = Run.Cup ? T("round" + Run.CupRound) : T("league");
            c.Centred(208, round + "   " + TacticsScreen.FormationNames[(int)Run.Shape], Blue);
            return;
        }

        c.Text(24, 36, T("on"), Blue);
        c.Text(149, 36, T("bench"), Blue);
        for (int i = 0; i < 12; i++)
        {
            int x = i < 6 ? 14 : 138, y = 52 + i % 6 * 17, p = Run.Player(i);
            string name = NameOf(p);
            if (name.Length > 10) name = name[..10];
            SlotAt(Area.Squad, i, p, name, x - 8, y - 2, 116, 16);
            RowTarget(i, x - 8, y - 2, 116, 16);
            if (i == _cursor) c.Marker(x - 9, y);
            c.Text(x, y, $"{p + 1,2} {name}", i == _picked ? UiColors.Heart : i == _cursor ? Gold : White);
            // Show every player's condition without obscuring long names.
            c.Fill(x + 24, y + 9, 60, 2, UiColors.Dim);
            if (Run.Mood(p) != 0) c.Fill(x + 24, y + 9, 4 * Run.Mood(p), 2, Blue);
        }
        c.Centred(158, $"{Role(_cursor)}   {T("mood")} {Run.Mood(Run.Player(_cursor))}/15", Blue);
        c.Centred(181, T(Current == Page.Talk ? "profile" : _picked >= 0 ? "replace" : "swap"), Gold);
        c.Centred(204, "B — " + T(_picked >= 0 ? "cancel" : "back"), White);
    }

    private void PaintReply(UiCanvas c)
    {
        int player = Run.Player(_cursor), now = Run.Mood(player);
        c.Objects.Add(new UiObject(T358SpriteImage.MenuType, WaitingLayout.CoachFrame(Frame), 31, 69,
            Kit: T358SpriteImage.MenuKits[0]));
        c.Text(56, 38, T("coach"), Blue);
        c.Text(56, 54, T("ask." + _question), White);
        c.Dots(12, 244, 77, UiColors.Other);
        c.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0, 31, 112, player / 6, player % 6,
            Kit: T358SpriteImage.MenuKits[0]));
        c.Text(56, 91, $"{NameOf(player)}   /   {Role(_cursor)}", Blue);
        c.Centred(116, T("reply." + _line), White);
        c.Frame(16, 138, 224, 48, Blue);
        c.Centred(148, $"{T("before")} {_beforeTalk}    {T("after")} {now}", Gold);
        int delta = now - _beforeTalk;
        string change = delta == 0 ? T("steady") : delta.ToString("+0;-0", System.Globalization.CultureInfo.InvariantCulture);
        c.Centred(168, T("mood") + "  " + change, delta < 0 ? UiColors.Used : White);
        c.Centred(201, "A — " + T("next"), Blue);
    }

    private void PaintTactics(UiCanvas c)
    {
        TacticsScreen.DrawBoard(c, 32);
        var roles = TacticsScreen.Roles[(int)_shape];
        for (int pos = 0; pos < 6; pos++)
        {
            int role = roles[pos], p = _order[pos];
            int first = Array.IndexOf(roles, role);
            int x = TacticsScreen.RoleX[role];
            int y = TacticsScreen.RoleY[first == Array.LastIndexOf(roles, role) ? 0 : 1][first == pos ? 0 : 1] - 7;
            FieldSlot(pos, p, NameOf(p), x, y + 7);
            if (c.Sprites)
            {
                c.Objects.Add(new UiObject(T358SpriteImage.MenuType, TacticsScreen.Face, x, y, p / 6, p % 6));
                c.Objects.Add(new UiObject(T358SpriteImage.MenuType, TacticsScreen.LabelFrames[role], x, y));
            }
            else c.Text(x - 24, y - 4, Text[TacticsScreen.RoleNames[role]], White);
        }
        for (int f = 0; f < 3; f++)
        {
            int y = 48 + 20 * f;
            int shape = f;
            Click(190, y - 3, 66, 17, () => { _cursor = 0; _shape = (Formation)shape; });
            bool on = (int)_shape == f;
            if (on && _cursor == 0) c.Marker(191, y);
            c.Text(200, y, TacticsScreen.FormationNames[f], on ? Gold : UiColors.Dim);
        }
        for (int row = 0; row < TacticsScreen.PlanRows.Length; row++)
        {
            string[] ids = TacticsScreen.PlanRows[row];
            int y = 122 + 19 * row;
            int option = row + 1;
            Hit(6, y - 3, 244, 16, (click, at) =>
            {
                _cursor = option;
                if (click) Command(at < 128 ? Input.PadBits.Left : Input.PadBits.Right);
            });
            if (_cursor == row + 1) c.Marker(6, y);
            c.Text(16, y, Text[ids[0]], _cursor == row + 1 ? Gold : White);
            string value = Text[ids[1 + ((_plan >> (2 * row)) & 3)]];
            c.Text(240 - UiCanvas.Measure(value), y, value, Blue);
        }
        Click(16, 200, 224, 18, () => Command(Input.PadBits.A));
        c.Centred(205, T("apply"), Gold);
    }
}
