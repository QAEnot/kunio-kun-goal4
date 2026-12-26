using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Messages;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E24.c: the network lobby's Room phase as the captains' draft (developer 2026-12-09, NETPLAY.md §5): the common list in the middle,
/// side 0's six positions on the left and side 1's on the right (odd/even, 3/4 in goal), the items Готово and Сброс below.
/// It draws <see cref="Draft"/> (the server's state) and turns a captain's presses into requests (<see cref="Request"/>); the server
/// decides. Pad 0 steers it while this player is a captain (<see cref="PlayerId"/>); everybody else watches.
/// <list type="bullet">
/// <item>A on a list name selects it (again: clears it); the name turns red for everybody. A on an own position places the selected
/// player there (or swaps inside the team); with nobody selected it selects the player there. A in the list with an own player
/// selected returns that player to the list (one owed pick).</item>
/// <item>Start on a name of the list or the own team asks "make captain?": Да hands the captaincy over (a list player swaps).</item>
/// <item>Готово readies the captain (again: not ready); Сброс asks the other captain, who answers Да / Нет here.</item>
/// <item>B clears the selection or closes a question.</item>
/// </list>
/// E30.d: the spectators (names, count n / 16) on the bottom line (<see cref="Spectators"/>); a spectator's status says so.
/// </summary>
public sealed class DraftScreen : UiScreen
{
    /// <summary>The cursor's column: side 0's positions, the list, side 1's positions, the items under them.</summary>
    public enum Column { Left, List, Right, Items }

    public const int Positions = LobbyDraft.Positions, ShownList = 7;
    private const int Top = 48, PositionStep = 16, ListTop = 43, ListStep = 16, ItemsY = 160, StatusY = 180, HintY = 200, SpectatorsY = 212;
    private const byte Captain = 0x28;                                       // NES yellow
    private Column _back = Column.List;

    public DraftScreen(Strings text) : base(text) => Init();

    public CareerState? Career { get; set; }
    public event Action? OpenCareer;

    /// <summary>The server's draft (each LobbyState).</summary>
    public LobbyDraft Draft { get; set; } = LobbyDraft.Empty;

    /// <summary>This client's player id (0: none yet).</summary>
    public int PlayerId { get; set; }

    /// <summary>A player's name.</summary>
    public Func<int, string> NameOf { get; set; } = id => "#" + id;
    public Func<int, int> PingOf { get; set; } = _ => -1;

    /// <summary>False for a player whose game data differs (shown dim, cannot be placed).</summary>
    public Func<int, bool> Playable { get; set; } = _ => true;

    /// <summary>E25.v: why this player only watches (the own and the room's pack hash), shown under the status; empty when it plays.</summary>
    public string WatchReason { get; set; } = "";

    /// <summary>E30.d: this client is a spectator (not in the list, never drafted).</summary>
    public bool OwnSpectator { get; set; }

    /// <summary>E30.d: the spectators' line (count and names), empty when nobody watches.</summary>
    public string Spectators { get; set; } = "";

    /// <summary>E25.v: this client's player is in the room but may not be placed (other game data).</summary>
    public bool OwnWatching => PlayerId != 0 && !Playable(PlayerId);

    /// <summary>A request for the server: action, argument a, argument b (NETPLAY.md §3).</summary>
    public event Action<LobbyAction, int, int>? Request;

    public Column CursorColumn { get; private set; } = Column.List;
    public int CursorRow { get; private set; }

    /// <summary>The player offered the captaincy (the question is open), 0 for none.</summary>
    public int Offer { get; private set; }

    /// <summary>The side this player captains, -1 when not a captain.</summary>
    public int OwnSide => PlayerId == 0 ? -1 : Draft.Captain(0) == PlayerId ? 0 : Draft.Captain(1) == PlayerId ? 1 : -1;

    /// <summary>The other captain asked for a reset: this captain answers.</summary>
    public bool Answering => OwnSide >= 0 && Draft.ResetAskedBy >= 0 && Draft.ResetAskedBy != OwnSide;

    /// <summary>A question is open (the captaincy offer or the reset answer).</summary>
    public bool Question => Offer != 0 || Answering;

    /// <summary>The rows of a column (the list has one even when empty: the place to return a player to).</summary>
    public int Rows(Column column) => column switch
    {
        Column.List => Math.Max(1, Draft.List.Count),
        Column.Items => 2,
        _ => Positions,
    };

    /// <summary>The player under the cursor, 0 for none.</summary>
    public int Under => CursorColumn switch
    {
        Column.Left => Draft.At(0, CursorRow),
        Column.Right => Draft.At(1, CursorRow),
        Column.List => CursorRow < Draft.List.Count ? Draft.List[CursorRow] : 0,
        _ => 0,
    };

    protected override void Build() => Elements.Add(new Board(this));

    private (Slot From, Slot To, long Until)? _placement;
    internal bool AwaitingSelection => _placement.HasValue;

    internal override bool CanDrop(Slot from, Slot to)
    {
        int side = OwnSide;
        if (side < 0 || Career != null || Question || OwnSpectator || _placement != null || from.Id == 0) return false;
        Area own = side == 0 ? Area.Left : Area.Right;
        if (from.Area == own && Draft.At(side, from.Index) == from.Id)
        {
            if (to.Area is Area.Pool or Area.Return) return from.Id != PlayerId;
            return to.Area == own && from.Index != to.Index && Draft.At(side, to.Index) == to.Id;
        }
        if (from.Area != Area.Pool || from.Index >= Draft.List.Count || Draft.List[from.Index] != from.Id ||
            !Playable(from.Id) || to.Area != own || to.Id != 0 || Draft.At(side, to.Index) != 0) return false;
        if (Draft.Turn == side || Draft.Owed(side) > 0 || Draft.Captain(Draft.Turn) == 0) return true;
        for (int p = 0; p < Positions; p++) if (Draft.At(Draft.Turn, p) == 0) return false;
        return true;
    }

    internal override void Drop(Slot from, Slot to)
    {
        PlaySound(ChooseSound);
        if (to.Area is Area.Return or Area.Pool)
        {
            CursorColumn = Column.List;
            CursorRow = 0;
            Send(LobbyAction.Return, from.Id);
            return;
        }
        CursorColumn = OwnSide == 0 ? Column.Left : Column.Right;
        CursorRow = to.Index;
        if (Draft.Selected(OwnSide) == from.Id) Send(LobbyAction.Place, OwnSide, to.Index);
        else
        {
            _placement = (from, to, Environment.TickCount64 + 3000);
            Send(LobbyAction.Select, from.Id);
        }
    }

    // Only place the selected player once the server echoes that exact id. Recheck both
    // occupants, turn and captaincy in case somebody else edited the draft during the round trip.
    internal void ConfirmSelection()
    {
        if (_placement is not { } pending) return;
        _placement = null;
        if (Environment.TickCount64 > pending.Until || !CanDrop(pending.From, pending.To))
        {
            PlaySound(CancelSound);
            return;
        }
        if (Draft.Selected(OwnSide) == pending.From.Id) Send(LobbyAction.Place, OwnSide, pending.To.Index);
        else _placement = pending;
    }

    private void Cell(Column column, int index, int x, int y, int width, int height)
    {
        if (OwnSide < 0 || Question && column != Column.Items) return;
        Hit(x, y, width, height, (click, _) =>
        {
            if (column == Column.Items && CursorColumn != Column.Items) _back = CursorColumn;
            CursorColumn = column;
            CursorRow = index;
            if (click) Command(PadBits.A);
        });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if (_placement != null)
        {
            if ((pressed & PadBits.B) != 0) { _placement = null; Send(LobbyAction.Select, 0); }
            return true;
        }
        if (!Question && (pressed & PadBits.Select) != 0)
        {
            OpenCareer?.Invoke();
            return true;
        }
        int own = OwnSide;
        if (Career != null && _back == Column.Right) _back = Column.List;
        if (Career != null && CursorColumn == Column.Right) CursorColumn = Column.List;
        if (own < 0) { Offer = 0; return true; }
        if (Question && CursorColumn != Column.Items) { _back = CursorColumn; CursorColumn = Column.Items; CursorRow = 0; }
        if (CursorColumn != Column.Items) CursorRow = Math.Min(CursorRow, Rows(CursorColumn) - 1);
        if ((pressed & PadBits.Up) != 0 && !Question)
        {
            if (CursorColumn == Column.Items) { CursorColumn = _back; CursorRow = Rows(_back) - 1; }
            else if (CursorRow > 0) CursorRow--;
        }
        if ((pressed & PadBits.Down) != 0 && !Question && CursorColumn != Column.Items)
        {
            if (CursorRow < Rows(CursorColumn) - 1) CursorRow++;
            else { _back = CursorColumn; CursorColumn = Column.Items; CursorRow = 0; }
        }
        if ((pressed & (PadBits.Left | PadBits.Right)) != 0)
        {
            int step = (pressed & PadBits.Right) != 0 ? 1 : -1;
            if (CursorColumn == Column.Items) CursorRow ^= 1;
            else
            {
                CursorColumn = (Column)UiElement.Cycle((int)CursorColumn, step, Career == null ? 3 : 2);
                CursorRow = Math.Min(CursorRow, Rows(CursorColumn) - 1);
            }
        }
        if ((pressed & PadBits.A) != 0) Activate(own);
        else if ((pressed & PadBits.B) != 0)
        {
            if (Offer != 0) Offer = 0;
            else if (Answering) Send(LobbyAction.ResetAnswer, 0);
            else if (Draft.Selected(own) != 0) Send(LobbyAction.Select, 0);
        }
        else if ((pressed & PadBits.Start) != 0 && !Question)
        {
            int id = Under;
            bool offerable = CursorColumn == Column.List || CursorColumn == (own == 0 ? Column.Left : Column.Right);
            if (id != 0 && id != PlayerId && offerable && Playable(id)) Offer = id;
        }
        return true;
    }

    private void Activate(int own)
    {
        int selected = Draft.Selected(own);
        switch (CursorColumn)
        {
            case Column.Items when Offer != 0:
                if (CursorRow == 0) Send(LobbyAction.GiveCaptaincy, Offer);
                Offer = 0;
                break;
            case Column.Items when Answering:
                Send(LobbyAction.ResetAnswer, CursorRow == 0 ? 1 : 0);
                break;
            case Column.Items:
                if (CursorRow == 0) Send(Draft.Ready(own) ? LobbyAction.NotReady : LobbyAction.Ready);
                else if (Draft.ResetAskedBy < 0) Send(LobbyAction.ResetAsk);
                break;
            case Column.List:
                if (selected != 0 && Draft.Place(selected).Side == own) Send(LobbyAction.Return, selected);
                else if (Under != 0) Send(LobbyAction.Select, selected == Under ? 0 : Under);
                break;
            default:
                int side = CursorColumn == Column.Left ? 0 : 1;
                if (side != own) break;
                if (selected != 0) Send(LobbyAction.Place, own, CursorRow);
                else if (Under != 0) Send(LobbyAction.Select, Under);
                break;
        }
    }

    private void Send(LobbyAction action, int a = 0, int b = 0) => Request?.Invoke(action, a, b);

    /// <summary>The status line: the open question, the reset asked, whose turn it is, or what everybody waits for.</summary>
    public string Status()
    {
        int own = OwnSide;
        if (Offer != 0) return Text.Format("draft.offer", Short(NameOf(Offer), 12));
        if (Answering) return Text["draft.reset_ask"];
        if (Draft.ResetAskedBy >= 0) return Text["draft.reset_wait"];
        if (Career is { } career)
            return career.SaveFailed ? Text["career.error"] : career.Round >= 0 ? Text[$"career.round{career.Round}"] :
                Text.Format("net.career.standings", career.Wins, ClassicCareer.RequiredWins, career.Points, ClassicCareer.RequiredPoints);
        if (own < 0 && OwnSpectator) return Text["draft.spectator"];
        if (own < 0) return OwnWatching ? Text["draft.own_other_pack"] : Text["draft.watch"];
        int turn = Draft.Turn, captain = Draft.Captain(turn);
        return captain == 0 ? Text["draft.watch"] : Text.Format("draft.turn", Short(NameOf(captain), 12));
    }

    /// <summary>At most <paramref name="chars"/> characters (every glyph is 8 pixels wide).</summary>
    public static string Short(string name, int chars) => name.Length <= chars ? name : name.Substring(0, chars);

    private sealed class Board : UiElement
    {
        private static readonly int[] LabelX = { 8, 176 }, NameX = { 24, 192 }, MarkerX = { 0, 168 };
        private const int ListMarkerX = 96, ListNameX = 104;
        private readonly DraftScreen _s;
        public Board(DraftScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            LobbyDraft d = _s.Draft;
            Strings t = _s.Text;
            CareerState? career = _s.Career;
            canvas.Centred(8, UiHeader.Ball + " " + t[career == null ? "draft.title" : "net.career.title"], UiColors.Text);
            canvas.Text(NameX[0], 32, career == null ? Owed(t["draft.side0"], d.Owed(0)) : t["career.team"], UiColors.Tab);
            if (_s.Dragging && d.List.Count > 0) canvas.Text(ListMarkerX, 32, t["drag.return"], UiColors.Tab);
            else canvas.Text(ListNameX, 32, t["draft.list"], UiColors.Tab);
            if (career == null) canvas.Text(NameX[1], 32, Owed(t["draft.side1"], d.Owed(1)), UiColors.Tab);
            else
            {
                const int x = 168;
                canvas.Text(x, 32, t["career.rival"], UiColors.Tab);
                canvas.Text(x, Top, t["team." + career.Rival], Captain);
                if (career.Round < 0)
                {
                    canvas.Text(x, Top + 24, t["net.career.group"], UiColors.Other);
                    canvas.Text(x, Top + 40, t["career.played"] + " " + career.Meetings + "/3", UiColors.Text);
                    canvas.Text(x, Top + 56, t["career.award"] + " +" + career.Award, UiColors.Text);
                }
                else
                {
                    canvas.Text(x, Top + 24, t["net.career.cup"], UiColors.Other);
                    canvas.Text(x, Top + 40, (career.Round + 1) + "/4", UiColors.Text);
                }
            }
            int cursorSide = _s.OwnSide;
            for (int side = 0; side < (career == null ? 2 : 1); side++)
            {
                for (int p = 0; p < Positions; p++)
                {
                    int y = Top + PositionStep * p;
                    _s.Cell(side == 0 ? Column.Left : Column.Right, p, LabelX[side], y - 1, 80, PositionStep);
                    bool keeper = p == TeamLineup.Goalkeeper;
                    string label = career == null ? TeamLineup.PositionNumber(side, p).ToString()
                        : keeper ? t["draft.keeper"] : (p + 1).ToString();
                    canvas.Text(LabelX[side], y, label, UiColors.Other);
                    if (keeper && career == null) canvas.Text(LabelX[side], y + 8, t["draft.keeper"], UiColors.Other);
                    int id = d.At(side, p);
                    _s.SlotAt(side == 0 ? Area.Left : Area.Right, p, id, id == 0 ? "" : _s.NameOf(id),
                        LabelX[side] - 3, y - 2, 83, PositionStep);
                    if (id == 0) canvas.Dots(NameX[side], NameX[side] + 56, y + 6, UiColors.Dim);
                    else
                    {
                        canvas.Text(NameX[side], y, Short(_s.NameOf(id), 8), Colour(d, id));
                        DrawPing(canvas, NameX[side], y + 8, id);
                    }
                }

                if (d.Captain(side) != 0 && d.Ready(side)) canvas.Text(NameX[side], Top + PositionStep * Positions, t["draft.ready_mark"], UiColors.Board);
                if (d.Captain(side) != 0 && d.Turn == side && d.ResetAskedBy < 0) canvas.Text(LabelX[side], 32, "▶", UiColors.Text);   // the turn
            }

            _s.SlotAt(Area.Return, 0, 0, "", 93, 29, 72, 126);
            if (d.List.Count == 0)
            {
                canvas.Text(96, 136, t["drag.return"], UiColors.Tab);
                _s.Cell(Column.List, 0, 93, 133, 72, 14);
            }
            int first = _s.CursorColumn == Column.List ? Math.Max(0, _s.CursorRow - (ShownList - 1)) : 0;
            for (int i = first; i < d.List.Count && i < first + ShownList; i++)
            {
                int id = d.List[i];
                int y = ListTop + ListStep * (i - first);
                _s.SlotAt(Area.Pool, i, id, _s.NameOf(id), ListMarkerX - 2, y, 70, ListStep);
                if (_s.Playable(id)) _s.Cell(Column.List, i, ListMarkerX, y, 66, ListStep);
                canvas.Text(ListNameX, y, Short(_s.NameOf(id), 7), _s.Playable(id) ? Colour(d, id) : UiColors.Dim);
                DrawPing(canvas, ListNameX, y + 8, id);
            }

            bool question = _s.Question;
            string left = question ? t["draft.yes"] : d.Ready(Math.Max(0, cursorSide)) && cursorSide >= 0 ? t["draft.not_ready"] : t["draft.ready"];
            string right = question ? t["draft.no"] : t["draft.reset"];
            byte itemColour = cursorSide >= 0 ? UiColors.Text : UiColors.Other;
            _s.Cell(Column.Items, 0, 38, ItemsY - 3, 98, 14);
            _s.Cell(Column.Items, 1, 150, ItemsY - 3, 98, 14);
            canvas.Text(48, ItemsY, left, itemColour);
            canvas.Text(160, ItemsY, right, itemColour);
            canvas.Centred(StatusY, _s.Status(), question || (cursorSide < 0 && _s.OwnWatching) ? UiColors.Used : UiColors.Text);
            int under = cursorSide >= 0 && !question ? _s.Under : 0;
            if (under != 0 && !_s.Playable(under))                                     // E25.v: why a grey player cannot be picked
                canvas.Centred(HintY, t.Format("draft.other_pack", Short(_s.NameOf(under), 7)), UiColors.Used);
            else if (career != null && !question && !_s.OwnWatching) canvas.Centred(HintY, t["net.career.hint"], UiColors.Other);
            else if (cursorSide >= 0) canvas.Centred(HintY, t["draft.hint"], UiColors.Other);
            else if (_s.OwnWatching && _s.WatchReason.Length > 0) canvas.Centred(HintY, _s.WatchReason, UiColors.Other);
            if (_s.Spectators.Length > 0) canvas.Centred(SpectatorsY, Short(_s.Spectators, 32), UiColors.Other);   // E30.d

            if (cursorSide < 0) return;
            int row = _s.CursorRow;
            switch (_s.CursorColumn)
            {
                case Column.Items: canvas.Marker(row == 0 ? 40 : 152, ItemsY); break;
                case Column.List: canvas.Marker(ListMarkerX, ListTop + ListStep * (row - first)); break;
                case Column.Left: canvas.Marker(MarkerX[0], Top + PositionStep * row); break;
                default: canvas.Marker(MarkerX[1], Top + PositionStep * row); break;
            }
        }

        private void DrawPing(UiCanvas canvas, int x, int y, int id)
        {
            int ms = _s.PingOf(id);
            canvas.Text(x, y, ms < 0 ? "-" : ms + _s.Text["net.ping.unit"], UiColors.Tab);
        }

        private static string Owed(string title, int owed) => owed > 0 ? $"{title} +{owed}" : title;

        // Selected by a captain (red, for everybody), a captain (yellow), anybody else (white).
        private static byte Colour(LobbyDraft d, int id) =>
            d.Selected(0) == id || d.Selected(1) == id ? UiColors.Used : d.Captain(0) == id || d.Captain(1) == id ? Captain : UiColors.Text;
    }
}
