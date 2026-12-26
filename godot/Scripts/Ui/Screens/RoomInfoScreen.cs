using System;
using Kunio.Game.Content.Statistics;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E22.l: the network room when no game screen covers it (connecting, the match being set up, the result between games), in the UI
/// kit instead of Godot labels: a title, lines of information (the room, the hash warning, the super shot rule, the players with their
/// health), the actions (Следующая игра / Закончить серию for the host after a match, Выйти из комнаты) and the log's last lines.
/// The view fills it with <see cref="Set"/>; Up/Down move the cursor over the actions, A chooses one (<see cref="Chosen"/>).
/// </summary>
public sealed class RoomInfoScreen : UiScreen
{
    public readonly record struct Line(string Text, byte Colour);

    public const int Chars = 30;
    private const int Left = 16, Top = 36, RowStep = 10, LogLines = 4;
    private readonly List<Line> _lines = new();
    private readonly List<(string Id, string Label)> _actions = new();
    private readonly List<string> _log = new();

    public RoomInfoScreen(Strings text) : base(text) => Init();

    public string Title { get; set; } = "";

    internal MinibattleLeaders? Awards { get; set; }
    private int _page;
    private int Pages => Awards == null ? 0 : Math.Max(Awards.Scorers.Length, Math.Max(Awards.Defenders.Length, Awards.Keepers.Length));

    public int Cursor { get; private set; }

    /// <summary>The id of the action chosen with A.</summary>
    public event Action<string>? Chosen;

    public IReadOnlyList<Line> Lines => _lines;
    public IReadOnlyList<(string Id, string Label)> Actions => _actions;

    /// <summary>Replaces the information and the actions (the cursor stays on the same action id when it is still there).</summary>
    public void Set(IEnumerable<Line> lines, IEnumerable<(string Id, string Label)> actions)
    {
        string? at = Cursor < _actions.Count ? _actions[Cursor].Id : null;
        _lines.Clear();
        _lines.AddRange(lines);
        _actions.Clear();
        _actions.AddRange(actions);
        int found = _actions.FindIndex(a => a.Id == at);
        Cursor = found >= 0 ? found : 0;
    }

    /// <summary>The log's last lines, shown at the bottom.</summary>
    public void SetLog(IReadOnlyList<string> log)
    {
        _log.Clear();
        for (int i = Math.Max(0, log.Count - LogLines); i < log.Count; i++) _log.Add(log[i]);
    }

    protected override void Build() => Elements.Add(new Body(this));

    protected override bool Handle(int pad, byte pressed)
    {
        if (Pages > 1 && (pressed & (PadBits.Right | PadBits.Left)) != 0)
            _page = UiElement.Cycle(_page, (pressed & PadBits.Right) != 0 ? 1 : -1, Pages);
        int count = _actions.Count;
        if (count == 0) return true;
        if ((pressed & PadBits.Up) != 0) Cursor = (Cursor + count - 1) % count;
        if ((pressed & PadBits.Down) != 0) Cursor = (Cursor + 1) % count;
        if ((pressed & (PadBits.A | PadBits.Start)) != 0) Chosen?.Invoke(_actions[Cursor].Id);
        return true;
    }

    private static string Cut(string text, int chars) => text.Length <= chars ? text : text.Substring(0, chars);

    private sealed class Body : UiElement
    {
        private readonly RoomInfoScreen _s;
        public Body(RoomInfoScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            bool compact = _s.Awards != null && _s._actions.Count >= 4;
            canvas.Centred(compact ? 8 : 16, Cut(_s.Title, Chars + 2), UiColors.Text);
            int y = compact ? 24 : Top;
            // A full room can have 12 players and 16 spectators. Keep result actions in reach.
            int summary = _s.Awards == null ? 0 : _s.Pages > 1 ? 91 : 81;
            int limit = canvas.Height - 14 * _s._actions.Count - 12 - summary;
            foreach (Line line in _s._lines)
                foreach (string part in JoinMenuScreen.Wrap(line.Text, Chars))
                {
                    if (y + RowStep > limit) break;
                    canvas.Text(Left, y, part, line.Colour);
                    y += RowStep;
                }
            if (_s.Awards is { } awards)
            {
                if (_s.Pages > 1) _s.Arrows(16, y + 78, 224, 13);
                ResultsScreen.DrawAwards(canvas, _s.Text, awards, _s._page, _s.Pages, y + 3, 26);
                y += summary;
            }
            y += 6;
            for (int i = 0; i < _s._actions.Count; i++, y += 14)
            {
                int action = i;
                _s.Hit(Left, y - 3, 230, 14, (click, _) =>
                {
                    if (action >= _s._actions.Count) return;
                    _s.Cursor = action;
                    if (click) _s.Command(PadBits.A);
                });
                canvas.Text(Left + 8, y, Cut(_s._actions[i].Label, Chars - 1), UiColors.Text);
                if (i == _s.Cursor) canvas.Marker(Left, y);
            }
            int logY = canvas.Height - 12 - RowStep * _s._log.Count;
            if (logY < y + 4) return;                                           // no room left: the information goes first
            foreach (string entry in _s._log)
            {
                canvas.Text(Left, logY, Cut(entry, Chars), UiColors.Dim);
                logY += RowStep;
            }
        }
    }
}
