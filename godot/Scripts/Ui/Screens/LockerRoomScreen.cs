using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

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
/// </summary>
public sealed class LockerRoomScreen : UiScreen
{
    public enum Item { Tactics, Players, Play, Weather, Info, Stats, Music }

    /// <summary>05:90EE: the cursor's (column, row) in tiles of the NES screen.</summary>
    public static readonly (int Column, int Row)[] Places = { (5, 18), (5, 20), (5, 24), (17, 18), (17, 20), (17, 22), (17, 24) };

    /// <summary>05:90D2: the next cursor on Up, Down, Left, Right.</summary>
    public static readonly int[,] Moves = { { 2, 1, 3, 3 }, { 0, 2, 4, 4 }, { 1, 0, 6, 6 }, { 6, 4, 0, 0 }, { 3, 5, 1, 1 }, { 4, 6, 2, 2 }, { 5, 3, 2, 2 } };

    private static readonly string[] Ids = { "locker.tactics", "locker.players", "locker.play", "locker.weather", "locker.info", "locker.stats", "locker.music" };

    // NES rows are 8 lines; the UI canvas (224 lines) starts at NES line 8.
    private static int Y(int row) => row * 8 - 8;

    private readonly string _team;
    private readonly int _half;

    /// <param name="half">1-4 (overtime 3-4).</param>
    /// <param name="team">The team's name, shown under the title (whose captain steers).</param>
    /// <param name="pad">The captain's pad.</param>
    public LockerRoomScreen(Strings text, int half, string team, int pad) : base(text)
    {
        if (half < 1 || half > 4) throw new ArgumentOutOfRangeException(nameof(half));
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _half = half;
        _team = team ?? throw new ArgumentNullException(nameof(team));
        Owners = 1 << pad;
        Init();
    }

    /// <summary>The cursor 0-6 (<see cref="Item"/>).</summary>
    public int Cursor { get; private set; }

    /// <summary>Items that can be chosen. The original's team match: Тактика, В игру, Погода, Музыка; the host enables the ones whose
    /// screens exist (Тактика: E14.h.2; Погода, Музыка: E14.h.4, E14.h.5). Default: В игру.</summary>
    public HashSet<Item> Enabled { get; } = new() { Item.Play };

    /// <summary>A or Start on an enabled item.</summary>
    public event Action<Item>? Chosen;

    protected override void Build()
    {
        Strings t = Text;
        Elements.Add(new UiHeader(t["locker.title"]) { Y = Y(3) });
        Elements.Add(new Board(this) { Y = Y(5) });
        Elements.Add(new Menu(this) { Y = Y(16) });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        int move = (pressed & PadBits.Up) != 0 ? 0 : (pressed & PadBits.Down) != 0 ? 1 : (pressed & PadBits.Left) != 0 ? 2 : (pressed & PadBits.Right) != 0 ? 3 : -1;
        if (move >= 0) Cursor = Moves[Cursor, move];
        if ((pressed & PadBits.B) != 0) Cursor = (int)Item.Play;
        else if ((pressed & (PadBits.A | PadBits.Start)) != 0 && Enabled.Contains((Item)Cursor)) Chosen?.Invoke((Item)Cursor);
        return true;
    }

    // The half and the team, and the tactics board (a field on a stand, as T358's picture).
    private sealed class Board : UiElement
    {
        private readonly LockerRoomScreen _s;
        public Board(LockerRoomScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            canvas.Text(24, Y, _s.Text.Format("locker.half", _s._half), UiColors.Text);
            canvas.Text(24, Y + 16, _s._team, UiColors.Other);
            int x = 128, y = Y + 8, w = 80, h = 56;
            canvas.Fill(x, y, w, h, 0x2A);
            canvas.Frame(x, y, w, h, UiColors.Text);
            canvas.Frame(x + 4, y + 4, w - 8, h - 8, UiColors.Text);
            canvas.Fill(x + w / 2, y + 4, 1, h - 8, UiColors.Text);
            canvas.Frame(x + 4, y + h / 2 - 10, 10, 20, UiColors.Text);
            canvas.Frame(x + w - 14, y + h / 2 - 10, 10, 20, UiColors.Text);
            canvas.Fill(x + 4, y + h, 2, 6, UiColors.Text);                    // the stand's legs
            canvas.Fill(x + w - 6, y + h, 2, 6, UiColors.Text);
        }
    }

    // The box with the seven items at the original's cursor places; the cursor ▶ before the chosen one.
    private sealed class Menu : UiElement
    {
        private readonly LockerRoomScreen _s;
        public Menu(LockerRoomScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            canvas.Frame(24, Y, 208, 88, UiColors.Text);
            for (int i = 0; i < Places.Length; i++)
            {
                (int column, int row) = Places[i];
                bool on = _s.Enabled.Contains((Item)i);
                byte colour = !on ? UiColors.Dim : i == _s.Cursor ? UiColors.Text : UiColors.Other;
                canvas.Text(column * 8 + 8, LockerRoomScreen.Y(row), _s.Text[Ids[i]], colour);
                if (i == _s.Cursor) canvas.Text(column * 8, LockerRoomScreen.Y(row), "▶", UiColors.Text);
            }
        }
    }
}
