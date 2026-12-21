using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Boot;

/// <summary>The title has three actions. Game opens the modes, archive and data diagnostics.</summary>
public sealed class BootMenuScreen : UiScreen
{
    public enum Item { Game, Options, Exit, Play, Career, Network, Stats, Classic, Rom, Capture, Return }

    internal const int BannerHeight = 128;
    private const int BandWidth = 164, BandHeight = 22;
    internal const byte Ink = 0x4A; // after UiColors.TitleRed
    private const byte Gold = Ink + 1, Orange = Ink + 2, Blue = Ink + 3, Ice = Ink + 4, Disabled = Ink + 5;
    internal static readonly byte[] Colours = [12, 12, 45, 255, 213, 28, 255, 85, 32, 54, 65, 142, 123, 197, 255, 112, 121, 160];
    private static readonly Item[] Title = [Item.Game, Item.Options, Item.Exit];
    private readonly List<Item> _game = [Item.Play, Item.Career, Item.Network, Item.Stats];
    private readonly HashSet<Item> _enabled = [Item.Game, Item.Options, Item.Exit, Item.Stats, Item.Rom, Item.Return];

    public BootMenuScreen(Strings text, bool developer) : base(text)
    {
        if (developer) _game.AddRange([Item.Classic, Item.Rom, Item.Capture]);
        _game.Add(Item.Return);
        Developer = developer;
        Init();
    }

    public bool Developer { get; }
    public bool OnTitle { get; private set; } = true;
    public IReadOnlyList<Item> Items => OnTitle ? Title : _game;
    public int Cursor { get; private set; }
    public Item Current => Items[Cursor];
    private int FirstY => OnTitle ? BannerHeight + 18 : 32;
    private int StepY => OnTitle ? 26 : 14;

    public string? Message { get; private set; }
    public bool MessageOk { get; private set; }
    private bool _warning;
    public event Action<Item>? Chosen;

    public void Show(string text, bool ok, bool skippedMods = false)
    {
        Message = text;
        MessageOk = ok;
        _warning = !ok || skippedMods;
    }

    public bool IsEnabled(Item item) => _enabled.Contains(item);

    public void Enable(Item item, bool on)
    {
        if (on) _enabled.Add(item); else _enabled.Remove(item);
        if (!IsEnabled(Current)) Step(1);
    }

    protected override void Build() => Elements.Add(new Body(this));

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.B) != 0)
        {
            if (!OnTitle) SwitchPage();
            return true;
        }
        if ((pressed & PadBits.Up) != 0) Step(-1);
        if ((pressed & PadBits.Down) != 0) Step(1);
        if ((pressed & (PadBits.A | PadBits.Start)) != 0) Choose();
        return true;
    }

    public override bool Pointer(int x, int y, bool click)
    {
        int margin = OnTitle ? (UiCanvas.DefaultWidth - BandWidth) / 2 : 8;
        int top = FirstY - (OnTitle ? BandHeight / 2 - 4 : 3);
        if (x < margin || x >= UiCanvas.DefaultWidth - margin || y < top) return false;
        int row = (y - top) / StepY;
        if (row >= Items.Count || (OnTitle && (y - top) % StepY >= BandHeight) || !IsEnabled(Items[row])) return false;
        if (Cursor != row) { Cursor = row; PlaySound(MoveSound); }
        if (click) { PlaySound(ChooseSound); Choose(); }
        return true;
    }

    private void Choose()
    {
        if (!IsEnabled(Current)) return;
        if (Current is Item.Game or Item.Return) SwitchPage();
        else Chosen?.Invoke(Current);
    }

    private void SwitchPage()
    {
        OnTitle = !OnTitle;
        Cursor = 0;
        if (!IsEnabled(Current)) Step(1);
    }

    private void Step(int delta)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            Cursor = (Cursor + delta + Items.Count) % Items.Count;
            if (IsEnabled(Current)) break;
        }
    }

    private string Label(Item item) => Text[item switch
    {
        Item.Game => "boot.game",
        Item.Options => "boot.options",
        Item.Exit => "boot.exit",
        Item.Play => "boot.play",
        Item.Career => "career.title",
        Item.Network => "boot.network",
        Item.Stats => "stats.title",
        Item.Classic => "boot.classic",
        Item.Rom => "boot.use_rom",
        Item.Capture => "boot.capture",
        Item.Return => "common.back",
        _ => throw new ArgumentOutOfRangeException(nameof(item)),
    }];

    private sealed class Body(BootMenuScreen menu) : UiElement
    {
        public override void Draw(UiCanvas canvas, bool focused)
        {
            canvas.Clear(Ink);
            if (menu.OnTitle) DrawTitle(canvas);
            else DrawGame(canvas);
        }

        private static void Centre(UiCanvas canvas, int y, string text, byte colour) =>
            BootFont.For(canvas.Font).Draw(canvas.Pixels, canvas.Width, (canvas.Width - UiCanvas.Measure(text)) / 2, y, text, colour);

        private void DrawTitle(UiCanvas canvas)
        {
            int centre = canvas.Width / 2;
            Span<byte> label = stackalloc byte[BandWidth / 2 * PixelFont.Size];
            for (int i = 0; i < Title.Length; i++)
            {
                int y = menu.FirstY + i * menu.StepY;
                bool selected = i == menu.Cursor;
                if (selected)
                {
                    // A slanted band and speed stripes echo the lettering above it.
                    for (int line = 0; line < BandHeight; line++)
                    {
                        int x = centre - BandWidth / 2 + (BandHeight / 2 - line) / 2;
                        int row = y + 4 - BandHeight / 2 + line;
                        canvas.Fill(x, row, BandWidth, 1, line >= BandHeight - 2 ? Orange : Gold);
                        for (int j = 1; j <= 3; j++)
                        {
                            byte colour = j == 1 ? Orange : j == 2 ? Gold : Blue;
                            canvas.Fill(x - 9 * j, row, 6, 1, colour);
                            canvas.Fill(x + BandWidth - 6 + 9 * j, row, 6, 1, colour);
                        }
                    }
                }
                string text = menu.Label(Title[i]);
                int width = UiCanvas.Measure(text);
                byte ink = selected ? Ink : UiColors.Text;
                if (width > BandWidth / 2 || width == 0) { Centre(canvas, y, text, ink); continue; }
                // Double the pack's own glyphs on the title only.
                label.Clear();
                BootFont.For(canvas.Font).Draw(label, width, 0, 0, text, ink);
                for (int row = 0; row < PixelFont.Size; row++)
                    for (int col = 0; col < width; col++)
                        if (label[row * width + col] != 0) canvas.Fill(centre - width + 2 * col, y - 4 + 2 * row, 2, 2, ink);
            }
            if (menu._warning) Centre(canvas, 215, menu.Text["boot.warning"], Gold);
        }

        private void DrawGame(UiCanvas canvas)
        {
            Centre(canvas, 10, menu.Label(Item.Game), Gold);
            canvas.Fill(12, 23, canvas.Width - 24, 1, Blue);
            int y = menu.FirstY;
            for (int i = 0; i < menu.Items.Count; i++, y += menu.StepY)
            {
                Item item = menu.Items[i];
                bool selected = i == menu.Cursor;
                if (selected) canvas.Fill(8, y - 3, canvas.Width - 16, 13, Blue);
                byte colour = !menu.IsEnabled(item) ? Disabled : selected ? Gold :
                    item is Item.Classic or Item.Rom or Item.Capture ? Ice : UiColors.Text;
                Centre(canvas, y, menu.Label(item), colour);
            }
            canvas.Fill(12, y + 1, canvas.Width - 24, 1, Blue);
            y += 9;
            void Write(string text, byte colour)
            {
                foreach (string paragraph in text.Split('\n'))
                    foreach (string line in JoinMenuScreen.Wrap(paragraph, 30))
                    {
                        if (y > canvas.Height - 10) return;
                        BootFont.For(canvas.Font).Draw(canvas.Pixels, canvas.Width, 8, y, line, colour);
                        y += 10;
                    }
            }
            if (menu.Message != null) Write(menu.Message, menu.MessageOk ? Ice : Gold);
            if (!menu.MessageOk)
            {
                Write(menu.Text["boot.hint"], Ice);
                if (menu.Developer) Write(menu.Text["boot.hint_developer"], Ice);
            }
        }
    }
}
