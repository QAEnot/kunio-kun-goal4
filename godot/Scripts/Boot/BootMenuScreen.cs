using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Boot;

/// <summary>Game opens the modes and archive. In debug builds Select opens the developer tools from Game.</summary>
public sealed class BootMenuScreen : UiScreen
{
    public enum Item { Game, Options, Exit, Play, Career, Network, Stats, Classic, Rom, Capture, Return }
    private enum Page { Title, Game, Tools }

    internal const int BannerHeight = 128;
    private const int BandHeight = 22;
    internal const byte Ink = 0x4A; // after UiColors.TitleRed
    private const byte Gold = Ink + 1, Orange = Ink + 2, Blue = Ink + 3, Ice = Ink + 4, Disabled = Ink + 5;
    internal static readonly byte[] Colours = [12, 12, 45, 255, 213, 28, 255, 85, 32, 54, 65, 142, 123, 197, 255, 112, 121, 160];
    private static readonly Item[] Title = [Item.Game, Item.Options, Item.Exit];
    private static readonly Item[] Game = [Item.Play, Item.Career, Item.Network, Item.Stats, Item.Return];
    private static readonly Item[] Tools = [Item.Classic, Item.Rom, Item.Capture, Item.Return];
    private readonly HashSet<Item> _enabled = [Item.Game, Item.Options, Item.Exit, Item.Stats, Item.Rom, Item.Return];

    public BootMenuScreen(Strings text, bool developer) : base(text)
    {
        Developer = developer;
        Init();
    }

    public bool Developer { get; }
    private Page _page = Page.Title;
    public bool OnTitle => _page == Page.Title;
    public IReadOnlyList<Item> Items => _page switch { Page.Title => Title, Page.Game => Game, _ => Tools };
    public int Cursor { get; private set; }
    public Item Current => Items[Cursor];
    private bool Diagnostics => _page == Page.Tools || (_page == Page.Game && _warning);
    private int BandWidth => OnTitle ? 164 : 180;
    private int FirstY => OnTitle ? BannerHeight + 18 : Diagnostics ? 32 : 68;
    private int StepY => OnTitle ? 26 : Diagnostics ? 14 : 30;

    public string? Message { get; private set; }
    public bool MessageOk { get; private set; }
    private bool _warning;
    public event Action<Item>? Chosen;
    internal event Action? PageChanged;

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
            if (!OnTitle) GoBack();
            return true;
        }
        if (Developer && !OnTitle && (pressed & PadBits.Select) != 0)
        {
            Open(_page == Page.Game ? Page.Tools : Page.Game);
            return true;
        }
        if ((pressed & PadBits.Up) != 0) Step(-1);
        if ((pressed & PadBits.Down) != 0) Step(1);
        if ((pressed & (PadBits.A | PadBits.Start)) != 0) Choose();
        return true;
    }

    public override bool Pointer(int x, int y, bool click)
    {
        int margin = Diagnostics ? 8 : (UiCanvas.DefaultWidth - BandWidth) / 2;
        int top = FirstY - (Diagnostics ? 3 : BandHeight / 2 - 4);
        if (x < margin || x >= UiCanvas.DefaultWidth - margin || y < top) return false;
        int row = (y - top) / StepY;
        if (row >= Items.Count || (!Diagnostics && (y - top) % StepY >= BandHeight) || !IsEnabled(Items[row])) return false;
        if (Cursor != row) { Cursor = row; PlaySound(MoveSound); }
        if (click) { PlaySound(ChooseSound); Choose(); }
        return true;
    }

    private void Choose()
    {
        if (!IsEnabled(Current)) return;
        if (Current == Item.Game) Open(Page.Game);
        else if (Current == Item.Return) GoBack();
        else Chosen?.Invoke(Current);
    }

    private void GoBack() => Open(_page == Page.Tools ? Page.Game : Page.Title);

    private void Open(Page page)
    {
        _page = page;
        Cursor = 0;
        if (!IsEnabled(Current)) Step(1);
        PageChanged?.Invoke();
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
        Item.Play => "menu.minibattle",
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
            if (menu.Diagnostics) DrawDiagnostics(canvas);
            else DrawMenu(canvas);
        }

        private static void Centre(UiCanvas canvas, int y, string text, byte colour) =>
            BootFont.For(canvas.Font).Draw(canvas.Pixels, canvas.Width, (canvas.Width - UiCanvas.Measure(text)) / 2, y, text, colour);

        private void DrawMenu(UiCanvas canvas)
        {
            int centre = canvas.Width / 2;
            int bandWidth = menu.BandWidth;
            if (!menu.OnTitle)
            {
                string heading = menu.Label(Item.Game);
                LargeLabel(canvas, 30, heading, Gold);
                int line = centre - UiCanvas.Measure(heading) - 32;
                if (line > 0)
                {
                    canvas.Fill(20, 33, line, 2, Blue);
                    canvas.Fill(canvas.Width - 20 - line, 33, line, 2, Blue);
                }
            }
            for (int i = 0; i < menu.Items.Count; i++)
            {
                Item item = menu.Items[i];
                int y = menu.FirstY + i * menu.StepY;
                bool selected = i == menu.Cursor;
                if (selected)
                {
                    // A slanted band and speed stripes echo the lettering above it.
                    for (int line = 0; line < BandHeight; line++)
                    {
                        int x = centre - bandWidth / 2 + (BandHeight / 2 - line) / 2;
                        int row = y + 4 - BandHeight / 2 + line;
                        canvas.Fill(x, row, bandWidth, 1, line >= BandHeight - 2 ? Orange : Gold);
                        for (int j = 1; j <= 3; j++)
                        {
                            byte colour = j == 1 ? Orange : j == 2 ? Gold : Blue;
                            canvas.Fill(x - 9 * j, row, 6, 1, colour);
                            canvas.Fill(x + bandWidth - 6 + 9 * j, row, 6, 1, colour);
                        }
                    }
                }
                byte ink = !menu.IsEnabled(item) ? Disabled : selected ? Ink : UiColors.Text;
                if (menu.OnTitle) LargeLabel(canvas, y, menu.Label(item), ink);
                else Centre(canvas, y, menu.Label(item), ink);
            }
            if (menu._warning) Centre(canvas, 215, menu.Text["boot.warning"], Gold);
        }

        private void LargeLabel(UiCanvas canvas, int y, string text, byte ink)
        {
            int width = UiCanvas.Measure(text);
            if (width > menu.BandWidth / 2 || width == 0) { Centre(canvas, y, text, ink); return; }
            Span<byte> label = stackalloc byte[width * PixelFont.Size];
            label.Clear();
            BootFont.For(canvas.Font).Draw(label, width, 0, 0, text, ink);
            for (int row = 0; row < PixelFont.Size; row++)
                for (int col = 0; col < width; col++)
                    if (label[row * width + col] != 0) canvas.Fill(canvas.Width / 2 - width + 2 * col, y - 4 + 2 * row, 2, 2, ink);
        }

        private void DrawDiagnostics(UiCanvas canvas)
        {
            Centre(canvas, 10, menu._page == Page.Tools ? menu.Text["boot.tools"] : menu.Label(Item.Game), Gold);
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
                if (menu.Developer) Write(menu.Text[menu._page == Page.Tools ? "boot.hint_developer" : "boot.open_tools"], Ice);
            }
        }
    }
}
