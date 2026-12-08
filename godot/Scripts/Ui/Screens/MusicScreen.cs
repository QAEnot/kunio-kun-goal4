using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.h.5: the locker room's "Музыка", T358's 02/8B (the original's 02/0B, <c>ClassicMenuScreen0B</c>, with a longer list): "⚽ Выбери
/// музыку своей команде", the left column Рандом and Ромхак1-5, the right column eight tunes (<see cref="T358Music.List"/>). The cursor's
/// row is played at once (<see cref="Preview"/>, as 02/0B and 02/8B request it); A or Start takes it (<see cref="Chosen"/>), B leaves
/// without a change. Rows whose tune is not in the pack (the T358 ones without its sound image) are dimmed and skipped.
/// <para>E18.n: the layout of the hack's 02/8B (capture <c>locker-47</c>, client y = NES y − 8): the title from column 1, the right column
/// at column 11 and the left one at column 2 on rows 6 + 3 × line, each item white over a dotted rule 11 lines below its top; the
/// cheerleader (<see cref="Cheerleader"/>) at the left. The cursor is the hack's <c>$05CA</c> (emulator probe): it starts on Рандом, Up and
/// Down step through rows 0-13 with a wrap (Ромхак5 and Карнавал Nekketsu are neighbours), Left and Right go to the other column's item
/// on the same line, and nowhere from the right column's first two lines.</para>
/// </summary>
public sealed class MusicScreen : UiScreen
{
    public const int Left = 6, Right = 8;

    /// <summary>E18.n: the cheerleader's frames (type 7) and their lengths in frames, the hack's 100-frame cycle from the screen's first
    /// frame (emulator probe of object 0 on 02/8B).</summary>
    public static readonly (int Frame, int Length)[] Cheer =
    {
        (0, 16), (5, 2), (4, 3), (3, 4), (1, 16), (3, 4), (4, 3), (5, 2),
        (2, 16), (5, 2), (4, 3), (3, 4), (1, 16), (3, 4), (4, 3), (5, 2),
    };

    private readonly bool _t358;

    // NES rows are 8 lines; the UI canvas starts at NES line 8.
    private static int Y(int row) => row * 8 - 8;

    /// <param name="t358">The pack has T358's sound image: its tunes ($51-$56) can be played.</param>
    public MusicScreen(Strings text, bool t358, int pad) : base(text)
    {
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _t358 = t358;
        Owners = 1 << pad;
        Init();
    }

    /// <summary>Index into <see cref="T358Music.List"/>: 0-5 the left column, 6-13 the right one. E18.n: Рандом when the screen opens.</summary>
    public int Row { get; private set; }

    /// <summary>E18.n: frames since the screen opened, from 1 (the cheerleader's animation).</summary>
    public long Frame { get; set; } = 1;

    /// <summary>The cursor moved to a row: play its sound.</summary>
    public event Action<byte>? Preview;

    /// <summary>A or Start: the row (0 = Рандом).</summary>
    public event Action<int>? Chosen;

    /// <summary>B.</summary>
    public event Action? Closed;

    public bool Available(int row) => T358Music.List[row] < 0x51 || _t358;

    /// <summary>E18.n: the cheerleader's frame <paramref name="frame"/> frames after the screen opened (from 1).</summary>
    public static int CheerFrame(long frame)
    {
        long t = (frame - 1) % 100;
        if (t < 0) t += 100;
        foreach ((int f, int length) in Cheer)
        {
            if (t < length) return f;
            t -= length;
        }
        return 0;
    }

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["music.title"]) { Y = Y(3), X = 8 });
        Elements.Add(new Cheerleader(this));
        Elements.Add(new Lists(this) { Y = Y(6) });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & (PadBits.A | PadBits.Start)) != 0) { Chosen?.Invoke(Row); return true; }
        if ((pressed & PadBits.B) != 0) { Closed?.Invoke(); return true; }
        int row = Row, count = T358Music.List.Length;
        if ((pressed & (PadBits.Up | PadBits.Down)) != 0)
        {
            int step = (pressed & PadBits.Up) != 0 ? count - 1 : 1;
            do row = (row + step) % count; while (!Available(row));
        }
        else if ((pressed & (PadBits.Left | PadBits.Right)) != 0)
        {
            // The columns are bottom-aligned: the left one starts two lines lower.
            int other = row < Left ? row + Left + 2 : row - Left - 2;
            if (other >= 0 && Available(other)) row = other;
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

    /// <summary>E18.n: the cheerleader, the hack's object 0 at (48, 88): type 7, colour block <see cref="T358SpriteImage.CheerleaderBlock"/>
    /// over the menu kit of side 0.</summary>
    private sealed class Cheerleader : UiElement
    {
        private readonly MusicScreen _s;
        public Cheerleader(MusicScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused) =>
            canvas.Objects.Add(new UiObject(T358SpriteImage.VictoryType, CheerFrame(_s.Frame), 48, 88 - 7, Kit: T358SpriteImage.MenuKits[0],
                Block: T358SpriteImage.CheerleaderBlock));
    }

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
                int x = left ? 16 : 88, y = Y + 24 * line;
                string name = row is > 0 and < Left ? _s.Text.Format("music.romhack", row) : _s.Text[NameId(row)];
                byte colour = _s.Available(row) ? UiColors.Text : UiColors.Dim;
                canvas.Text(x, y, name, colour);
                canvas.Dots(x + 1, left ? 72 : 224, y + 11, colour);
                if (row == _s.Row) canvas.Marker(x - 8, y);
            }
        }
    }
}
