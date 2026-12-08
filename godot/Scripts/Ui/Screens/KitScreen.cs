using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E20.d: the locker room's "Форма" (not in the original or T358; design E20.a §4): "⚽ Форма команды" and the team's kits (E20.b), the
/// default first, each with a swatch of its shirt and shorts. Up and Down step through them with a wrap, A or Start takes the cursor's kit
/// (<see cref="Chosen"/>), B leaves without a change (<see cref="Closed"/>). The swatches are canvas indices <see cref="Swatch"/>, coloured
/// by the view from <see cref="KitRow.Shirt"/> and <see cref="KitRow.Shorts"/>.
/// </summary>
public sealed class KitScreen : UiScreen
{
    /// <summary>At most 8 kits a team (E20.b, <c>KitFile.MaxKitsPerTeam</c>).</summary>
    public const int MaxRows = 8;

    /// <summary>The first canvas index of the swatches: row r's shirt is <c>FirstSwatch + 2r</c>, its shorts the next one.</summary>
    public const byte FirstSwatch = 0x50;

    private readonly IReadOnlyList<KitRow> _rows;

    // NES rows are 8 lines; the UI canvas starts at NES line 8.
    private static int Y(int row) => row * 8 - 8;

    /// <param name="rows">The team's kits, the default first (1-8).</param>
    /// <param name="current">The row of the kit chosen so far.</param>
    public KitScreen(Strings text, int pad, IReadOnlyList<KitRow> rows, int current = 0) : base(text)
    {
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        if (rows is null || rows.Count == 0 || rows.Count > MaxRows) throw new ArgumentException("A team has 1-8 kits.", nameof(rows));
        _rows = rows;
        Row = current >= 0 && current < rows.Count ? current : 0;
        Owners = 1 << pad;
        Init();
    }

    public IReadOnlyList<KitRow> Rows => _rows;

    /// <summary>The cursor's row.</summary>
    public int Row { get; private set; }

    /// <summary>A or Start: the row.</summary>
    public event Action<int>? Chosen;

    /// <summary>B.</summary>
    public event Action? Closed;

    /// <summary>The canvas index of row <paramref name="row"/>'s shirt (part 0) or shorts (part 1).</summary>
    public static byte Swatch(int row, int part) => (byte)(FirstSwatch + row * 2 + part);

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["kit.title"]) { Y = Y(3), X = 8 });
        Elements.Add(new List(this) { Y = Y(6) });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & (PadBits.A | PadBits.Start)) != 0) { Chosen?.Invoke(Row); return true; }
        if ((pressed & PadBits.B) != 0) { Closed?.Invoke(); return true; }
        if ((pressed & PadBits.Up) != 0) Row = (Row + _rows.Count - 1) % _rows.Count;
        else if ((pressed & PadBits.Down) != 0) Row = (Row + 1) % _rows.Count;
        return true;
    }

    // A line of 24 lines per kit: the marker, the name over a dotted rule, the shirt and shorts swatches (white-framed) at the right.
    private sealed class List : UiElement
    {
        private readonly KitScreen _s;
        public List(KitScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            for (int row = 0; row < _s._rows.Count; row++)
            {
                int x = 32, y = Y + 24 * row;
                KitRow kit = _s._rows[row];
                string name = kit.Name.Length == 0 ? _s.Text["kit.default"] : kit.Name.ToUpperInvariant();
                canvas.Text(x, y, name, row == _s.Row ? UiColors.Text : UiColors.Other);
                canvas.Dots(x + 1, 152, y + 11, UiColors.Text);
                if (row == _s.Row) canvas.Marker(x - 8, y);
                for (int part = 0; part < 2; part++)
                {
                    int sx = 168 + part * 24;
                    canvas.Frame(sx - 1, y - 2, 18, 14, UiColors.Text);
                    canvas.Fill(sx, y - 1, 16, 12, Swatch(row, part));
                }
            }
        }
    }
}

/// <summary>E20.d: a kit of the list: its name ("" = the default) and the RGB of its field players' shirt and shorts.</summary>
public readonly record struct KitRow(string Name, (byte R, byte G, byte B) Shirt, (byte R, byte G, byte B) Shorts);
