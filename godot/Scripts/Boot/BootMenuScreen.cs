using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Boot;

/// <summary>
/// E22.m: the boot screen in the UI kit (E15.c made it with Godot controls): the game's title, the hint, the items Играть, Сетевая
/// игра, Настройки and, in developer builds, the original game, a ROM instead of the pack and a start from a capture; the pack's
/// or the ROM's message under them (white when loaded, red on an error). Up/Down move over the enabled items, A or Start chooses
/// (<see cref="Chosen"/>).
/// </summary>
public sealed class BootMenuScreen : UiScreen
{
    public enum Item { Play, Career, Network, Options, Stats, Classic, Rom, Capture }

    private const int Chars = 30, ItemX = 40, RowStep = 13;
    private readonly List<Item> _items;
    private readonly HashSet<Item> _enabled = new();

    public BootMenuScreen(Strings text, bool developer) : base(text)
    {
        _items = new List<Item> { Item.Play, Item.Career, Item.Network, Item.Options, Item.Stats };
        if (developer) _items.AddRange(new[] { Item.Classic, Item.Rom, Item.Capture });
        Developer = developer;
        _enabled.Add(Item.Options);
        _enabled.Add(Item.Stats);
        _enabled.Add(Item.Rom);
        Init();
    }

    public bool Developer { get; }

    public IReadOnlyList<Item> Items => _items;

    public int Cursor { get; private set; }

    public Item Current => _items[Cursor];

    /// <summary>The message under the items (the pack loaded, or why not), null for none.</summary>
    public string? Message { get; private set; }

    public bool MessageOk { get; private set; }

    public event Action<Item>? Chosen;

    public void Show(string text, bool ok)
    {
        Message = text;
        MessageOk = ok;
    }

    public bool IsEnabled(Item item) => _enabled.Contains(item);

    /// <summary>Enables or disables <paramref name="item"/>; the cursor goes to the first enabled item when its own is disabled.</summary>
    public void Enable(Item item, bool on)
    {
        if (on) _enabled.Add(item); else _enabled.Remove(item);
        if (!IsEnabled(Current)) Cursor = Math.Max(0, _items.FindIndex(IsEnabled));
    }

    /// <summary>E25.y: puts the cursor on <paramref name="item"/> when it is shown and enabled (Играть once the game data loads).</summary>
    public void Select(Item item)
    {
        int at = _items.IndexOf(item);
        if (at >= 0 && IsEnabled(item)) Cursor = at;
    }

    protected override void Build() => Elements.Add(new Body(this));

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.Up) != 0) Step(-1);
        if ((pressed & PadBits.Down) != 0) Step(+1);
        if ((pressed & (PadBits.A | PadBits.Start)) != 0 && IsEnabled(Current)) Chosen?.Invoke(Current);
        return true;
    }

    private void Step(int delta)
    {
        for (int i = 1; i <= _items.Count; i++)
        {
            int next = ((Cursor + delta * i) % _items.Count + _items.Count) % _items.Count;
            if (!IsEnabled(_items[next])) continue;
            Cursor = next;
            return;
        }
    }

    private string Label(Item item) => Text[item switch
    {
        Item.Play => "boot.play",
        Item.Career => "career.title",
        Item.Network => "boot.network",
        Item.Options => "boot.options",
        Item.Stats => "stats.title",
        Item.Classic => "boot.classic",
        Item.Rom => "boot.use_rom",
        _ => "boot.capture",
    }];

    private sealed class Body : UiElement
    {
        private readonly BootMenuScreen _s;
        public Body(BootMenuScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            int y = 16;
            foreach (string line in JoinMenuScreen.Wrap(_s.Text["boot.title"], Chars))
            {
                canvas.Centred(y, line, UiColors.Text);
                y += 10;
            }
            y += 4;
            canvas.Dots(16, canvas.Width - 16, y, UiColors.Text);
            y += 12;
            for (int i = 0; i < _s._items.Count; i++, y += RowStep)
            {
                Item item = _s._items[i];
                byte colour = _s.IsEnabled(item) ? (item >= Item.Classic ? UiColors.Other : UiColors.Text) : UiColors.Dim;
                string label = _s.Label(item);
                if (label.Length > Chars - 2) label = label.Substring(0, Chars - 2);
                canvas.Text(ItemX - (item >= Item.Classic ? 24 : 0), y, label, colour);
                if (i == _s.Cursor) canvas.Marker(ItemX - (item >= Item.Classic ? 24 : 0) - 8, y);
            }
            y += 6;
            var lines = new List<(string, byte)>();
            if (_s.Message != null)
                foreach (string line in JoinMenuScreen.Wrap(_s.Message, Chars)) lines.Add((line, _s.MessageOk ? UiColors.Text : UiColors.Used));
            if (!_s.MessageOk)                                                  // the hint where the pack is missing or broken
            {
                string hint = _s.Text["boot.hint"] + (_s.Developer ? " " + _s.Text["boot.hint_developer"] : "");
                foreach (string line in JoinMenuScreen.Wrap(hint, Chars)) lines.Add((line, UiColors.Dim));
            }
            foreach ((string line, byte colour) in lines)
            {
                if (y > canvas.Height - 16) break;
                canvas.Text(16, y, line, colour);
                y += 10;
            }
        }
    }
}
