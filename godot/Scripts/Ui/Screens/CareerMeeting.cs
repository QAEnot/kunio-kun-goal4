using System;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

internal sealed partial class CareerScreen
{
    private static readonly string[] Marks = { "=", "+", "-", "?" };
    private int _slot, _callLine, _improved, _worse;
    private readonly int[] _beforeCall = new int[12];

    private void HandleMeeting(int dx, int dy, bool back, bool choose)
    {
        int p = Run.Player(_slot);
        switch (Current)
        {
            case Page.Profile:
                if (back) Open(Page.Talk, _slot);
                else if (dx != 0) _slot = (_slot + dx + 12) % 12;
                else if (dy != 0) _cursor ^= 1;
                else if (choose && _cursor == 1) Open(Page.Gifts, Run.FirstItem);
                else if (choose)
                {
                    _beforeTalk = Run.Mood(p);
                    (_question, _line) = Run.Talk(p, (byte)Frame);
                    Open(Page.Reply, _slot);
                    KeepChanges();
                }
                break;
            case Page.Gifts:
                if (back) Open(Page.Profile, 1);
                else if (dy != 0) _cursor = (_cursor + dy + 12) % 12;
                else if (choose && _cursor >= Run.FirstItem)
                {
                    _beforeTalk = Run.Mood(p);
                    Run.Give(p, (CareerItem)_cursor);
                    Open(Page.Given, _cursor);
                    KeepChanges();
                }
                break;
            case Page.Given:
                if (back || choose) Open(Page.Gifts, _cursor);
                break;
            case Page.Phone:
                if (back) Open(Page.Locker, 4);
                else if (dy != 0) _cursor = (_cursor + dy + 4) % 4;
                else if (choose)
                {
                    for (int i = 0; i < 12; i++) _beforeCall[i] = Run.Mood(i);
                    Run.Call((CareerContact)_cursor);
                    _improved = _worse = 0;
                    for (int i = 0; i < 12; i++)
                    {
                        if (Run.Mood(i) > _beforeCall[i]) _improved++;
                        if (Run.Mood(i) < _beforeCall[i]) _worse++;
                    }
                    _callLine = (int)Frame;
                    Open(Page.Call, _cursor);
                    KeepChanges();
                }
                break;
            case Page.Call:
                if (back || choose) Open(Page.Phone, _cursor);
                break;
        }
    }

    private string Gift(int item) => T("item." + item);
    private string Effect(int p, int item) => item < 4 ? T("effect." + item) :
        T("reaction." + Run.Preference(p, (CareerItem)item)) + (item == 4 ? "  +10 HP" : "");

    private void PaintMeeting(UiCanvas c, Action<int, int, string> option)
    {
        int p = Run.Player(_slot);
        if (Current == Page.Phone)
        {
            for (int i = 0; i < 4; i++) option(56 + i * 27, i, T("number." + i));
            c.Centred(172, T("team_mood"), Blue);
            c.Centred(201, T("dial"), Gold);
            return;
        }
        if (Current == Page.Call)
        {
            c.Centred(41, T("number." + _cursor), Gold);
            switch ((CareerContact)_cursor)
            {
                case CareerContact.Misako:
                    c.Centred(87, T("tip." + (_callLine & 3)), White);
                    break;
                case CareerContact.League:
                    c.Centred(70, T(Run.Qualified ? "through" : "needed"), White);
                    if (!Run.Qualified)
                    {
                        c.Centred(94, T("wins") + "  " + Math.Max(0, ClassicCareer.RequiredWins - Run.Wins), Blue);
                        c.Centred(111, T("points") + "  " + Math.Max(0, ClassicCareer.RequiredPoints - Run.Points), Blue);
                    }
                    break;
                case CareerContact.Takashi:
                    for (int i = Run.FirstItem; i <= 4; i++)
                        c.Centred(63 + 14 * (i - Run.FirstItem), Gift(i) + "  " + T("effect." + i), White);
                    break;
                case CareerContact.Hotline:
                    c.Centred(87, T("tip." + (4 + (_callLine & 1))), White);
                    break;
            }
            c.Dots(12, 244, 142, UiColors.Other);
            c.Centred(162, $"{T("mood")}   +{_improved}   -{_worse}", Blue);
            c.Centred(201, "A — " + T("next"), Gold);
            return;
        }

        c.Centred(32, $"{NameOf(p)}  /  {Role(_slot)}  /  {Run.Mood(p)}/15", Gold);
        if (Current == Page.Profile)
        {
            var card = PlayerCards.Read(_rom, p / 6, p % 6);
            c.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0, 40, 89, p / 6, p % 6,
                Kit: T358SpriteImage.MenuKits[0]));
            c.Text(72, 53, $"HP  {card.Hp} + {Run.BonusHp(p)}", White);
            c.Text(72, 69, T("power") + "  " + card.Strength, White);
            c.Text(72, 85, T("speed") + "  " + card.SpeedLetter, White);
            c.Dots(12, 244, 103, UiColors.Other);
            int y = 114;
            for (int i = 0; i <= 4; i++)
                if (Run.Equipped(p, (CareerItem)i)) { c.Centred(y, Gift(i), Blue); y += 12; }
            if (y == 114) c.Centred(123, T("none"), Blue);
            option(157, 0, T("talk"));
            option(175, 1, T("gifts"));
            c.Centred(201, T("cycle"), Blue);
        }
        else if (Current == Page.Gifts)
        {
            SlotAt(Area.Recipient, _slot, p, NameOf(p), 9, 25, 238, 20);
            for (int i = 0; i < 12; i++)
            {
                int y = 49 + 11 * i;
                if (_cursor == i) c.Marker(10, y);
                bool locked = i < Run.FirstItem;
                SlotAt(Area.Gift, i, i, Gift(i), 10, y - 1, 236, 11);
                if (!locked) RowTarget(i, 10, y - 1, 236, 11);
                byte color = locked ? UiColors.Dim : _cursor == i ? Gold : White;
                c.Text(22, y, Gift(i), color);
                string mark = locked ? T("wins") + " " + (4 - i) * 4 :
                    Run.Equipped(p, (CareerItem)i) ? T("worn") : i < 4 ? "" :
                    Marks[Run.Preference(p, (CareerItem)i)];
                c.Text(236 - UiCanvas.Measure(mark), y, mark, color);
            }
            c.Dots(12, 244, 182, UiColors.Other);
            c.Centred(190, Effect(p, _cursor), Blue);
            c.Centred(206, T(_cursor < Run.FirstItem ? "locked" : "give"), Gold);
        }
        else
        {
            c.Centred(68, Gift(_cursor), White);
            c.Centred(91, Effect(p, _cursor), Blue);
            c.Centred(124, $"{T("before")} {_beforeTalk}    {T("after")} {Run.Mood(p)}", Gold);
            if (Run.Equipped(p, (CareerItem)_cursor)) c.Centred(151, T("equipped"), White);
            c.Centred(201, "A — " + T("next"), Blue);
        }
    }
}
