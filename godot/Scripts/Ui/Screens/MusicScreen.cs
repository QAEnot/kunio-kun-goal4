using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.h.5: the locker room's "Музыка", T358's 02/8B (the original's 02/0B, <c>ClassicMenuScreen0B</c>, with a longer list): "⚽ Выбери
/// музыку своей команде", the left column Рандом and Ромхак1-5, the right column eight tunes (<see cref="T358Music.List"/>). The cursor's
/// row is played at once (<see cref="Preview"/>, as 02/0B and 02/8B request it); A or Start takes it (<see cref="Chosen"/>), B leaves
/// without a change. Rows whose tune is not in the pack (the T358 ones without its sound image) are dimmed and skipped.
/// </summary>
public sealed class MusicScreen : UiScreen
{
    public const int Left = 6, Right = 8;

    private readonly bool _t358;

    /// <param name="t358">The pack has T358's sound image: its tunes ($51-$56) can be played.</param>
    /// <param name="chosen">The match's tune now (<c>$055A</c>), to put the cursor on; 0: none.</param>
    public MusicScreen(Strings text, bool t358, byte chosen, int pad) : base(text)
    {
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _t358 = t358;
        Owners = 1 << pad;
        int row = Array.IndexOf(T358Music.List, chosen);
        Row = row > 0 && Available(row) ? row : Left;                          // the first tune of the right column
        Init();
    }

    /// <summary>Index into <see cref="T358Music.List"/>: 0-5 the left column, 6-13 the right one.</summary>
    public int Row { get; private set; }

    /// <summary>The cursor moved to a row: play its sound.</summary>
    public event Action<byte>? Preview;

    /// <summary>A or Start: the row (0 = Рандом).</summary>
    public event Action<int>? Chosen;

    /// <summary>B.</summary>
    public event Action? Closed;

    public bool Available(int row) => T358Music.List[row] < 0x51 || _t358;

    protected override void Build()
    {
        Elements.Add(new UiLabel("⚽ " + Text["music.title"]) { Y = 16 });
        Elements.Add(new Lists(this) { Y = 48 });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & (PadBits.A | PadBits.Start)) != 0) { Chosen?.Invoke(Row); return true; }
        if ((pressed & PadBits.B) != 0) { Closed?.Invoke(); return true; }
        int row = Row;
        bool left = row < Left;
        int index = left ? row : row - Left, count = left ? Left : Right;
        if ((pressed & (PadBits.Up | PadBits.Down)) != 0)
        {
            int step = (pressed & PadBits.Up) != 0 ? count - 1 : 1;
            do index = (index + step) % count; while (!Available((left ? 0 : Left) + index));
            row = (left ? 0 : Left) + index;
        }
        else if ((pressed & (PadBits.Left | PadBits.Right)) != 0)
        {
            // The columns are bottom-aligned as on T358's screen: the left one starts two rows lower.
            int line = left ? index + 2 : index;
            row = left ? Left + line : Math.Max(0, line - 2);
            while (!Available(row)) row = row + 1 < T358Music.List.Length ? row + 1 : Left;
        }
        if (row != Row)
        {
            Row = row;
            Preview?.Invoke(T358Music.List[row]);
        }
        return true;
    }

    /// <summary>The text id of a row's name.</summary>
    public static string NameId(int row) => row == 0 ? "music.random" : row < Left ? "music.romhack" : $"music.tune{row - Left}";

    private sealed class Lists : UiElement
    {
        private readonly MusicScreen _s;
        public Lists(MusicScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            for (int row = 0; row < T358Music.List.Length; row++)
            {
                bool left = row < Left;
                int line = left ? row + 2 : row - Left;
                int x = left ? 24 : 104, y = Y + 16 * line;
                string name = row is > 0 and < Left ? _s.Text.Format("music.romhack", row) : _s.Text[NameId(row)];
                byte colour = !_s.Available(row) ? UiColors.Dim : row == _s.Row ? UiColors.Text : UiColors.Other;
                canvas.Text(x, y, name, colour);
                if (row == _s.Row) canvas.Text(x - 10, y, "▶", UiColors.Text);
            }
        }
    }
}
