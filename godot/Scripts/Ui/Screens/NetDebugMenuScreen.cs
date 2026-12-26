using System;
using System.Collections.Generic;
using System.Globalization;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E31.e (developer 2026-12-17): the local netplay debug mode's screen in the UI kit: «Ботов: ◀ N ▶» (1-11), a table of the bots
/// (name, ping, jitter, loss), then Применить ко всем (the first bot's values), Начать, Назад. Up/Down move the cursor; on a bot row
/// Left/Right change the value of the chosen column and A moves to the next column (ping → jitter → loss); on Ботов Left/Right change
/// the count. B is Назад. The names are the ones the bots join with (short random + <c>_b</c>, <see cref="DebugRoomSettings.Names"/>).
/// <para>E31.f: <see cref="InRoom"/>: the same table over the lobby of a running debug room: the count is fixed and there is no
/// Начать.</para>
/// </summary>
public sealed class NetDebugMenuScreen : UiScreen
{
    public enum Item { Apply, Start, Back }

    private const int CountY = 26, HeaderY = 40, BotTop = 52, BotStep = 10, ActionsY = 166, ActionStep = 11, MessageY = 202, MessageStep = 10;
    private static readonly int[] ColumnX = { 96, 136, 200 };

    public NetDebugMenuScreen(Strings text, DebugRoomSettings settings, IReadOnlyList<string> names, bool inRoom = false) : base(text)
    {
        InRoom = inRoom;
        _items = inRoom ? new[] { Item.Apply, Item.Back } : new[] { Item.Apply, Item.Start, Item.Back };
        Cursor = inRoom ? 1 : 0;
        Settings = settings;
        Names = names;
        Init();
    }

    private readonly Item[] _items;

    public bool InRoom { get; }
    public DebugRoomSettings Settings { get; }
    public IReadOnlyList<string> Names { get; }

    /// <summary>0: Ботов; 1 .. Count: the bots; then the actions.</summary>
    public int Cursor { get; private set; }

    /// <summary>The column changed by Left/Right on a bot row: 0 ping, 1 jitter, 2 loss.</summary>
    public int Column { get; private set; }

    public string? Message { get; set; }

    public event Action<Item>? Chosen;

    /// <summary>A value changed (the view stores the settings).</summary>
    public event Action? Changed;

    private int Rows => 1 + Settings.Count + _items.Length;

    private int BotAt(int cursor) => cursor >= 1 && cursor <= Settings.Count ? cursor - 1 : -1;

    private Item? ActionAt(int cursor) => cursor > Settings.Count ? _items[cursor - Settings.Count - 1] : null;

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["net.debug"]) { Y = 10, X = 64 });
        Elements.Add(new Table(this));
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.Up) != 0) MoveRow(-1);
        if ((pressed & PadBits.Down) != 0) MoveRow(1);
        int step = (pressed & PadBits.Right) != 0 ? 1 : (pressed & PadBits.Left) != 0 ? -1 : 0;
        int bot = BotAt(Cursor);
        if (Cursor == 0 && step != 0)
        {
            Settings.Count = 1 + UiElement.Cycle(Settings.Count - 1, step, DebugRoomSettings.MaxBots);
            Changed?.Invoke();
        }
        else if (bot >= 0 && step != 0)
        {
            BotLag lag = Settings.Bots[bot];
            (int value, int max, int increment) = Column switch
            {
                0 => (lag.Ping, DebugRoomSettings.MaxPing, DebugRoomSettings.PingStep),
                1 => (lag.Jitter, DebugRoomSettings.MaxJitter, DebugRoomSettings.JitterStep),
                _ => (lag.Loss, DebugRoomSettings.MaxLoss, DebugRoomSettings.LossStep)
            };
            if (value == 0 && step < 0 || value == max && step > 0) step = -step * (max / increment);
            Settings.Change(bot, Column, step);
            Changed?.Invoke();
        }
        else if (bot >= 0 && (pressed & PadBits.A) != 0) Column = (Column + 1) % 3;
        else if (ActionAt(Cursor) is { } action && (pressed & (PadBits.A | PadBits.Start)) != 0)
        {
            if (action == Item.Apply) { Settings.ApplyToAll(); Changed?.Invoke(); }
            Chosen?.Invoke(action);
        }
        else if ((pressed & PadBits.B) != 0) Chosen?.Invoke(Item.Back);
        else if ((pressed & PadBits.Start) != 0 && !InRoom) Chosen?.Invoke(Item.Start);
        return true;
    }

    private void MoveRow(int step)
    {
        Cursor = (Cursor + Rows + step) % Rows;
        if (InRoom && Cursor == 0) Cursor = step > 0 ? 1 : Rows - 1;              // the count is fixed
        Message = null;
    }

    /// <summary>The value of <paramref name="column"/> as shown: ping «120», jitter «20», loss «5%».</summary>
    public static string Value(BotLag lag, int column) => column switch
    {
        0 => lag.Ping.ToString(CultureInfo.InvariantCulture),
        1 => lag.Jitter.ToString(CultureInfo.InvariantCulture),
        _ => lag.Loss.ToString(CultureInfo.InvariantCulture) + "%",
    };

    private sealed class Table : UiElement
    {
        private readonly NetDebugMenuScreen _s;
        public Table(NetDebugMenuScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (!_s.InRoom) _s.Hit(24, CountY - 2, 152, 12, (click, at) =>
            {
                _s.Cursor = 0;
                if (click) _s.Command(at < 116 ? PadBits.Left : PadBits.Right);
            });
            canvas.Text(24, CountY, _s.Text["net.debug.count"], UiColors.Other);
            canvas.Text(ColumnX[0], CountY, _s.InRoom ? _s.Settings.Count.ToString(CultureInfo.InvariantCulture)
                : "◀ " + _s.Settings.Count.ToString(CultureInfo.InvariantCulture) + " ▶", UiColors.Text);
            if (_s.Cursor == 0) canvas.Marker(16, CountY);

            canvas.Text(24, HeaderY, _s.Text["net.debug.bot"], UiColors.Dim);
            canvas.Text(ColumnX[0], HeaderY, _s.Text["net.debug.ping"], UiColors.Dim);
            canvas.Text(ColumnX[1], HeaderY, _s.Text["net.debug.jitter"], UiColors.Dim);
            canvas.Text(ColumnX[2], HeaderY, _s.Text["net.debug.loss"], UiColors.Dim);
            for (int i = 0; i < _s.Settings.Count; i++)
            {
                int y = BotTop + BotStep * i;
                int row = i + 1;
                _s.Hit(16, y - 1, 228, BotStep, (click, at) =>
                {
                    _s.Cursor = row;
                    _s.Column = at < ColumnX[1] - 4 ? 0 : at < ColumnX[2] - 4 ? 1 : 2;
                    if (click) _s.Command(at < ColumnX[_s.Column] + 10 ? PadBits.Left : PadBits.Right);
                });
                bool here = _s.Cursor == i + 1;
                canvas.Text(24, y, _s.Names[i], UiColors.Text);
                for (int c = 0; c < 3; c++)
                    canvas.Text(ColumnX[c], y, Value(_s.Settings.Bots[i], c), here && _s.Column == c ? UiColors.Used : UiColors.Text);
                if (here) canvas.Marker(16, y);
            }

            for (int a = 0; a < _s._items.Length; a++)
            {
                int y = ActionsY + ActionStep * a;
                int action = _s.Settings.Count + 1 + a;
                _s.Hit(16, y - 1, 228, ActionStep, (click, _) =>
                {
                    _s.Cursor = action;
                    if (click) _s.Command(PadBits.A);
                });
                canvas.Text(24, y, _s.Text[_s._items[a] switch
                {
                    Item.Apply => "net.debug.apply",
                    Item.Start => "net.debug.start",
                    _ => "common.back",
                }], UiColors.Text);
                if (_s.ActionAt(_s.Cursor) == _s._items[a]) canvas.Marker(16, y);
            }

            string hint = _s.Message ?? (_s.BotAt(_s.Cursor) >= 0 ? _s.Text["net.debug.hint"] : "");
            int line = 0;
            foreach (string text in JoinMenuScreen.Wrap(hint, 30))
            {
                if (line == 2) break;
                canvas.Centred(MessageY + MessageStep * line++, text, _s.Message != null ? UiColors.Used : UiColors.Other);
            }
        }
    }
}
