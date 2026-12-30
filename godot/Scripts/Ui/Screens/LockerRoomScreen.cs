using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.h.1: the locker room before a half, as T358's 02/84 (research: tasks/E14-new-ui/h-lineup-screen/NOTES.md), which restyles the
/// original's half-time menu 02/04 (<c>ClassicHalfTimeMenu</c>): "⚽ Раздевалка", the half, the tactics board, and a box of seven items
/// in two columns. The cursor and its moves are the original's tables; one captain steers it.
/// <list type="bullet">
/// <item>Positions 05:90EE (column, row in tiles) and moves 05:90D2 (up, down, left, right) of cursors 0-6.</item>
/// <item>A or Start on an enabled item raises <see cref="Chosen"/>; on a disabled one nothing happens (05:92BF $FF: Игроки, Информация,
/// Характ—ки in a team match). B puts the cursor on В игру (the original resets it to 2).</item>
/// </list>
/// E18.j: the layout of the hack's 02/84 (capture <c>locker-00</c>, background cells, client y = 8 × row − 8): the title from column 9, the
/// half centred over the board on a tile, the board drawn as the hack's tiles show it, the coach and the captain of the side whose turn
/// it is (<see cref="Figures"/>), items white when enabled and teal when not, no team name.
/// </summary>
public sealed class LockerRoomScreen : UiScreen
{
    /// <summary>The original's seven items, then E20.d's Форма (<see cref="Kit"/>, not in the original).</summary>
    public enum Item { Tactics, Players, Play, Weather, Info, Stats, Music, Kit }

    /// <summary>05:90EE: the cursor's (column, row) in tiles of the NES screen. E20.d: Форма in the left column's free row 22.</summary>
    public static readonly (int Column, int Row)[] Places = { (5, 18), (5, 20), (5, 24), (17, 18), (17, 20), (17, 22), (17, 24), (5, 22) };

    /// <summary>05:90D2: the next cursor on Up, Down, Left, Right.</summary>
    public static readonly int[,] Moves = { { 2, 1, 3, 3 }, { 0, 2, 4, 4 }, { 1, 0, 6, 6 }, { 6, 4, 0, 0 }, { 3, 5, 1, 1 }, { 4, 6, 2, 2 }, { 5, 3, 2, 2 } };

    private static readonly string[] Ids = { "locker.tactics", "locker.players", "locker.play", "locker.weather", "locker.info", "locker.stats", "locker.music", "locker.kit" };

    /// <summary>The next cursor on <paramref name="move"/> (0 Up, 1 Down, 2 Left, 3 Right): <see cref="Moves"/>; E20.d: with Форма enabled
    /// (before the first half) it sits between Игроки and В игру, beside Характ—ки.</summary>
    public int Next(int cursor, int move)
    {
        if (!Enabled.Contains(Item.Kit)) return Moves[cursor, move];
        if (cursor == (int)Item.Kit) return move switch { 0 => (int)Item.Players, 1 => (int)Item.Play, _ => (int)Item.Stats };
        if (cursor == (int)Item.Players && move == 1 || cursor == (int)Item.Play && move == 0 || cursor == (int)Item.Stats && move >= 2) return (int)Item.Kit;
        return Moves[cursor, move];
    }

    // NES rows are 8 lines; the UI canvas (224 lines) starts at NES line 8.
    private static int Y(int row) => row * 8 - 8;

    private readonly int _half;
    public LockerFigures? TeamFigures { get; set; }

    /// <param name="half">1-4 (overtime 3-4).</param>
    /// <param name="pad">The captain's pad.</param>
    /// <param name="figures">E18.j: the coach and captain of the side at the menu; null: none.</param>
    public LockerRoomScreen(Strings text, int half, int pad, LockerFigures? figures = null) : base(text)
    {
        if (half < 1 || half > 4) throw new ArgumentOutOfRangeException(nameof(half));
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _half = half;
        TeamFigures = figures;
        Owners = 1 << pad;
        Init();
    }

    /// <summary>E18.j: frames since the screen opened, from 1 (the figures' animation).</summary>
    public long Frame { get; set; } = 1;

    /// <summary>The cursor 0-7 (<see cref="Item"/>). E18.j: В игру when the screen opens, as the hack's <c>$05CA</c> = 2 on 02/84 for each
    /// side (emulator probe).</summary>
    public int Cursor { get; private set; } = (int)Item.Play;

    /// <summary>Items that can be chosen. The original's team match: Тактика, В игру, Погода, Музыка; the host enables the ones whose
    /// screens exist (Тактика: E14.h.2; Погода, Музыка: E14.h.4, E14.h.5). Default: В игру.</summary>
    public HashSet<Item> Enabled { get; } = new() { Item.Play };

    /// <summary>A or Start on an enabled item.</summary>
    public event Action<Item>? Chosen;

    /// <summary>E20.g: whether В игру is refused now (the two sides' kits clash): the cursor goes to Форма and the screen says why.</summary>
    public Func<bool>? PlayBlocked { get; set; }

    /// <summary>E20.g: В игру was refused and the clash is still there.</summary>
    public bool Refused => _refused && PlayBlocked?.Invoke() == true;

    /// <summary>E20.g: В игру refused.</summary>
    public event Action? PlayRefused;

    private bool _refused;

    internal void Follow(int cursor, bool refused)
    {
        if (cursor >= Places.Length) return;
        Cursor = cursor;
        _refused = refused;
    }

    /// <summary>E20.m: a line under the box when nothing is refused (the network game: "ready, waiting for the others"); null: none.</summary>
    public string? Status { get; set; }

    protected override void Build()
    {
        Strings t = Text;
        Elements.Add(new UiHeader(t["locker.title"]) { Y = Y(3), X = 72 });
        Elements.Add(new Board(this) { Y = Y(5) });
        Elements.Add(new Figures(this));
        Elements.Add(new Menu(this) { Y = Y(16) });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        int move = (pressed & PadBits.Up) != 0 ? 0 : (pressed & PadBits.Down) != 0 ? 1 : (pressed & PadBits.Left) != 0 ? 2 : (pressed & PadBits.Right) != 0 ? 3 : -1;
        if (move >= 0) Cursor = Next(Cursor, move);
        if ((pressed & PadBits.B) != 0) Cursor = (int)Item.Play;
        else if ((pressed & (PadBits.A | PadBits.Start)) != 0 && Enabled.Contains((Item)Cursor))
        {
            if (Cursor == (int)Item.Play && PlayBlocked?.Invoke() == true)
            {
                _refused = true;
                if (Enabled.Contains(Item.Kit)) Cursor = (int)Item.Kit;
                PlayRefused?.Invoke();
                return true;
            }
            Chosen?.Invoke((Item)Cursor);
        }
        return true;
    }

    // E18.j: the half and the tactics board, as the hack's background tiles 02/84 draw them (columns 16-25, rows 5-14): a black edge, a
    // white band of 2 px, a black line, the green field with 2-px white lines (outline, halfway line, centre circle, two boxes), and two
    // legs with feet. Y is the half's line; the board starts 8 lines lower.
    internal static void DrawPitch(UiCanvas canvas, int y) => Board.DrawPitch(canvas, y);

    private sealed class Board : UiElement
    {
        private const int Left = 128, Width = 80, Black = 0x0F;

        // The centre circle's rows from its top (x from the circle's left edge, pairs of first and last pixel; 14 rows, 14 px wide).
        private static readonly (int From, int To)[][] Circle =
        {
            new[] { (4, 9) }, new[] { (2, 11) }, new[] { (1, 3), (6, 7), (10, 12) }, new[] { (1, 2), (6, 7), (11, 12) },
            new[] { (0, 1), (6, 7), (12, 13) }, new[] { (0, 1), (6, 7), (12, 13) }, new[] { (0, 1), (6, 7), (12, 13) },
            new[] { (0, 1), (6, 7), (12, 13) }, new[] { (0, 1), (6, 7), (12, 13) }, new[] { (0, 1), (6, 7), (12, 13) },
            new[] { (1, 2), (6, 7), (11, 12) }, new[] { (1, 3), (6, 7), (10, 12) }, new[] { (2, 11) }, new[] { (4, 9) },
        };

        private readonly LockerRoomScreen _s;
        public Board(LockerRoomScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            string half = _s.Text.Format("locker.half", _s._half);
            canvas.Text((Left + Width / 2 - UiCanvas.Measure(half) / 2) & ~7, Y, half, UiColors.Text);
            DrawPitch(canvas, Y + 8);
        }

        internal static void DrawPitch(UiCanvas canvas, int y)
        {
            byte white = UiColors.Text;
            int x = Left;
            canvas.Fill(x, y, Width, 56, Black);
            canvas.Fill(x + 1, y + 1, Width - 2, 54, white);
            canvas.Fill(x + 3, y + 3, Width - 6, 50, Black);
            canvas.Fill(x + 4, y + 4, Width - 8, 48, UiColors.Board);
            int fx = x + 8, fy = y + 8, fw = 64, fh = 40;                         // the field's outline
            Box(canvas, fx, fy, fw, fh);
            canvas.Fill(fx + 30, fy, 2, fh, white);                               // the halfway line
            Box(canvas, fx, fy + 8, 10, 24);                                      // the boxes
            Box(canvas, fx + fw - 10, fy + 8, 10, 24);
            for (int row = 0; row < Circle.Length; row++)
                foreach ((int from, int to) in Circle[row]) canvas.Fill(fx + 24 + from, fy + 13 + row, to - from + 1, 1, white);
            foreach (int leg in new[] { x, x + Width - 8 })
            {
                canvas.Fill(leg, y + 64, 8, 4, Black);                            // the foot
                canvas.Fill(leg + 1, y + 65, 6, 2, white);
                canvas.Fill(leg + 2, y + 56, 4, 8, Black);                        // the leg, white into the foot's top line
                canvas.Fill(leg + 3, y + 56, 2, 9, white);
            }
        }

        private static void Box(UiCanvas canvas, int x, int y, int w, int h)
        {
            canvas.Fill(x, y, w, 2, UiColors.Text);
            canvas.Fill(x, y + h - 2, w, 2, UiColors.Text);
            canvas.Fill(x, y, 2, h, UiColors.Text);
            canvas.Fill(x + w - 2, y, 2, h, UiColors.Text);
        }
    }

    // E18.j: the coach (T358 object 0 or 1: the side's position-0 character, frames D0/D1, each 9 frames) at (100, 114) and the captain
    // (object 10 or 11: the side's goalkeeper body, frames D2/D3: D3 for 6 frames three times a 62-frame round, from its 33rd frame) at
    // (60, 116), object y − 7 on the canvas (emulator probe, E18.j NOTES). The coach is drawn on top (the lower object).
    private sealed class Figures : UiElement
    {
        private readonly LockerRoomScreen _s;
        public Figures(LockerRoomScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (_s.TeamFigures is not { } figures) return;
            int coach = WaitingLayout.CoachFrame(_s.Frame), captain = WaitingLayout.CaptainFrame(_s.Frame);   // E30.e: shared with the waiting screen
            // E25.ab: the side's match pick (team select's or the Kit menu's), the keeper's kit on the captain.
            canvas.Objects.Add(new UiObject(T358SpriteImage.MenuType, coach, WaitingLayout.CoachX, WaitingLayout.CoachY, figures.Team, figures.Coach, Kit: figures.Kit.Field));
            canvas.Objects.Add(new UiObject(T358SpriteImage.MenuType, captain, WaitingLayout.CaptainX, WaitingLayout.CaptainY, figures.Team, figures.Captain, Keeper: true, Kit: figures.Kit.Keeper));
        }
    }

    // The box with the seven items at the original's cursor places; the cursor (the marker, E18.f) before the chosen one. E18.j: "Музыка ♪"
    // (the note is the hack's tile $4000/32).
    private sealed class Menu : UiElement
    {
        private readonly LockerRoomScreen _s;
        public Menu(LockerRoomScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (_s.Refused) canvas.Centred(Y + 91, _s.Text["teams.kit_clash"], UiColors.Used);   // E20.g: under the box
            else if (_s.Status != null) canvas.Centred(Y + 91, _s.Status, UiColors.Text);        // E20.m
            canvas.Frame(24, Y, 208, 88, UiColors.Text);                       // E18.j: 2 px, as the hack's tiles 40C-41A
            canvas.Frame(25, Y + 1, 206, 86, UiColors.Text);
            for (int i = 0; i < Places.Length; i++)
            {
                if (i == (int)Item.Kit && !_s.Enabled.Contains(Item.Kit)) continue;   // E20.d: only before the first half
                (int column, int row) = Places[i];
                int item = i;
                if (_s.Enabled.Contains((Item)item))
                    _s.Hit(column * 8, LockerRoomScreen.Y(row) - 2, 96, 13, (click, _) =>
                    {
                        _s.Cursor = item;
                        if (click) _s.Command(PadBits.A);
                    });
                byte colour = _s.Enabled.Contains((Item)i) ? UiColors.Text : UiColors.Other;     // E18.j: T358's white and teal
                canvas.Text(column * 8 + 8, LockerRoomScreen.Y(row), _s.Text[i == (int)Item.Players && _s.Enabled.Contains(Item.Players) ? "net.settings.bots" : Ids[i]], colour);
                if (i == _s.Cursor) canvas.Marker(column * 8, LockerRoomScreen.Y(row));
            }
        }
    }
}

/// <summary>E18.j: the locker room's figures: <paramref name="Team"/> the hack's team id, <paramref name="Kit"/> the side's match pick
/// (E25.ab: field kit on the coach, keeper kit on the captain), <paramref name="Coach"/> the character at position 0 and
/// <paramref name="Captain"/> the goalkeeper's (<c>$0532</c> + object).</summary>
public readonly record struct LockerFigures(int Team, KitPick Kit, int Coach, int Captain);
