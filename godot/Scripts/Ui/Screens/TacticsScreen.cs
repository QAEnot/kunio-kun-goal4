using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.h.2, E14.r: the tactics screen of the locker room, as T358's 02/87 (the original's 02/07, <c>ClassicMenuScreen7</c>, restyled;
/// tasks/E14-new-ui/r-tactics-t358/NOTES.md):
/// <list type="number">
/// <item>"⚽ Сменить расстановку? Да Нет": Да opens the list 2—1—2 / 1—2—2 / 2—2—1 (up/down, A takes it).</item>
/// <item>"⚽ Сделать замены? Да Нет": Да fills the positions 0-5 in turn, as 02/07's state 4: the cursor picks one of the six cards, A puts
/// that character on the position and goes to the next one. A character already put is dimmed and skipped by the cursor (developer,
/// 2026-12-02; the original refuses a repeat with a sound instead). B goes back one position and frees its character.</item>
/// <item>"⚽ План на игру", 02/07's state 5: four rows of three, the team's tactics byte <c>$05D3</c> (two bits a row: attack, shooting,
/// defence, the keeper coming out); for the team's computer players, also when none plays. A or Start on it ends with <see cref="Done"/>.</item>
/// </list>
/// Start ends at any step (positions not filled keep their characters). B on the first question leaves without a change.
/// <para>E18.l: the look of the hack's 02/87 page 1 (capture <c>locker-09</c>, emulator probe; client y = NES y − 8): the questions at
/// y 16 and 120 with Да / Нет at x 192 / 216; the board 160 × 80 at (24, 32); per position the face (type 5 frame 7, the head of its
/// character) and its role label (frames 3-6: GK, DF, MF, FW) at the hack's place (<see cref="RoleX"/>), the human's marker ①-⑫ with
/// Ⓒ for the captain above the label; the formations white at x 200, y 72-104; the cards in a 2-px box (16, 136)-(239, 215), the
/// number in the hack's square, HP white, strength blue, speed white, the behaviour icon coloured.</para>
/// </summary>
public sealed class TacticsScreen : UiScreen
{
    public enum Stage { FormationQuestion, Formations, SubstitutionQuestion, Assign, Plan }

    /// <summary>Roles of positions 0-5 by formation (01:BD00, research/notes/T358-LINEUP.md): 0 GK, 1 DF, 2 MF, 3 FW.</summary>
    public static readonly int[][] Roles =
    {
        new[] { 2, 3, 3, 1, 1, 0 },                                             // 2-1-2: MF FW FW DF DF GK
        new[] { 2, 3, 3, 2, 1, 0 },                                             // 1-2-2: MF FW FW MF DF GK
        new[] { 2, 3, 2, 1, 1, 0 },                                             // 2-2-1: MF FW MF DF DF GK
    };

    /// <summary>The rows of the plan: text ids of the title and its three values (values 0, 1, 2 of the row's two bits).</summary>
    public static readonly string[][] PlanRows =
    {
        new[] { "plan.attack", "plan.pass", "plan.medium", "plan.dribble" },
        new[] { "plan.shoot", "plan.always", "plan.sometimes", "plan.never" },
        new[] { "plan.defence", "plan.aggressive", "plan.medium", "plan.passive" },
        new[] { "plan.keeper", "plan.always", "plan.sometimes", "plan.never" },
    };

    /// <summary>The original's tactics default (05:86ED): every row its middle value.</summary>
    public const byte DefaultPlan = 0x55;

    internal static readonly string[] RoleNames = { "tactics.role.gk", "tactics.role.df", "tactics.role.mf", "tactics.role.fw" };   // E15.c
    internal static readonly string[] FormationNames = { "2—1—2", "1—2—2", "2—2—1" };

    private readonly int _team;

    /// <summary>E7.u: the sprite image's team that draws the faces (a mod team's own art), or -1: the team.</summary>
    public int FaceTeam { get; init; } = -1;
    /// <summary>Logical match team 0 or 1. Null preserves the career roster and human numbers.</summary>
    public int? MatchTeam { get; init; }
    private readonly Func<int, PlayerCard> _card;
    private readonly byte[] _characters;
    private readonly byte[] _before = new byte[TeamLineup.Positions];
    private readonly TeamLineup _start;

    /// <param name="team">T358 team id (names <see cref="T358Names.Id"/>, numbers <see cref="Teams.Number"/>).</param>
    /// <param name="card">The card of a character 0-5.</param>
    /// <param name="plan">The team's tactics byte (<c>$05D3</c>).</param>
    public TacticsScreen(Strings text, int team, TeamLineup lineup, Func<int, PlayerCard> card, int pad, byte plan = DefaultPlan) : base(text)
    {
        _start = lineup ?? throw new ArgumentNullException(nameof(lineup));
        _card = card ?? throw new ArgumentNullException(nameof(card));
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _team = team;
        _characters = lineup.Characters.ToArray();
        Formation = (int)lineup.Formation;
        Plan = plan;
        Owners = 1 << pad;
        Init();
    }

    public Stage Current { get; private set; }

    /// <summary>Да (true) or Нет under the cursor of the current question.</summary>
    public bool Yes { get; private set; }

    public int Formation { get; private set; }

    /// <summary>Assign: the position being filled (0-5) and the card (character 0-5) under the cursor.</summary>
    public int Position { get; private set; }
    public int Card { get; private set; }

    /// <summary>Plan: the row under the cursor (0-3).</summary>
    public int PlanRow { get; private set; }

    /// <summary>The tactics byte as chosen.</summary>
    public byte Plan { get; private set; }

    /// <summary>The character of each position now.</summary>
    public ReadOnlySpan<byte> Characters => _characters;

    /// <summary>Assign: a character is already on an earlier position.</summary>
    public bool Assigned(int character)
    {
        for (int p = 0; p < Position; p++) if (_characters[p] == character) return true;
        return false;
    }

    /// <summary>The value 0-2 of plan row <paramref name="row"/> (3 reads as 0, as 05:9CB3 does).</summary>
    /// <summary>E22.o: the plan rows the player changed on this screen (bit per row).</summary>
    public int PlanPicked { get; private set; }

    public int PlanValue(int row) { int v = Plan >> (2 * row) & 3; return v == 3 ? 0 : v; }

    /// <summary>The screen is closed: the line-up with the choices (the controllers and captain unchanged) and the tactics byte.</summary>
    public event Action<TeamLineup, byte>? Done;

    public TeamLineup ToLineup() => new((Formation)Formation, _characters, _start.Controllers, _start.Captain);

    protected override void Build()
    {
        Elements.Add(new Top(this) { Y = 0 });
        Elements.Add(new Bottom(this) { Y = 120 });
    }

    private void Finish() => Done?.Invoke(ToLineup(), Plan);

    // Reconstruct the unfilled part by exchanging shirts. A simple tail copy can duplicate
    // a footballer who was already assigned to an earlier position.
    private void FillOrder(Span<byte> order, bool preview)
    {
        _before.CopyTo(order);
        int count = preview ? Position + 1 : Position;
        for (int p = 0; p < count; p++)
        {
            byte choice = p == Position ? (byte)Card : _characters[p];
            int from = order.IndexOf(choice);
            order[from] = order[p];
            order[p] = choice;
        }
    }

    private void CompletePartial(bool preview = false)
    {
        if (Current != Stage.Assign) return;
        Span<byte> order = stackalloc byte[TeamLineup.Positions];
        FillOrder(order, preview);
        order.CopyTo(_characters);
    }

    internal override bool CanDrop(Slot from, Slot to)
    {
        if (from.Area is not (Area.Field or Area.Card) || to.Area is not (Area.Field or Area.Card) || from.Id < 0) return false;
        if (Current == Stage.Assign && from.Area == Area.Card && Assigned(from.Id)) return false;
        if (Current == Stage.Assign && to.Area == Area.Card && Assigned(to.Id)) return false;
        if (from.Area == Area.Field && to.Area == Area.Field) return from.Index != to.Index;
        if (Current == Stage.Assign && to.Area == Area.Field && to.Index >= Position) return true;
        return from.Id != to.Id;
    }

    internal override void Drop(Slot from, Slot to)
    {
        CompletePartial(preview: from.Area == Area.Field && from.Index == Position || to.Area == Area.Field && to.Index == Position);
        int a = Array.IndexOf(_characters, (byte)from.Id);
        int b = to.Area == Area.Field ? to.Index : Array.IndexOf(_characters, (byte)to.Id);
        if (a < 0 || b < 0) return;
        (_characters[a], _characters[b]) = (_characters[b], _characters[a]);
        if (Current == Stage.Assign) { Current = Stage.SubstitutionQuestion; Yes = false; }
        PlaySound(ChooseSound);
    }

    // A read-only replica must also know the order before a partial substitution.
    internal void WritePreview(Span<byte> state)
    {
        state[0] = (byte)Current;
        state[1] = (byte)(Yes ? 1 : 0);
        state[2] = (byte)Formation;
        state[3] = (byte)Position;
        state[4] = (byte)Card;
        state[5] = (byte)PlanRow;
        state[6] = Plan;
        state[7] = (byte)PlanPicked;
        _characters.CopyTo(state[8..]);
        _before.CopyTo(state[14..]);
    }

    internal void Follow(ReadOnlySpan<byte> state)
    {
        if (state[0] > (byte)Stage.Plan || state[2] >= Roles.Length || state[3] > TeamLineup.Positions ||
            state[4] >= TeamLineup.Positions || state[5] >= PlanRows.Length) return;
        bool assigning = state[0] == (byte)Stage.Assign;
        if (assigning && state[3] == TeamLineup.Positions) return;
        for (byte i = 0; i < TeamLineup.Positions; i++)
        {
            if (state[8 + i] >= TeamLineup.Positions || assigning && !state[14..].Contains(i)) return;
        }
        Current = (Stage)state[0];
        Yes = state[1] != 0;
        Formation = state[2];
        Position = state[3];
        Card = state[4];
        PlanRow = state[5];
        Plan = state[6];
        PlanPicked = state[7];
        state[8..14].CopyTo(_characters);
        state[14..].CopyTo(_before);
    }

    private void StartAssign()
    {
        Current = Stage.Assign;
        Position = 0;
        _characters.CopyTo(_before, 0);
        Card = _characters[0];
    }

    // The next card not yet put, from <from> in steps of <step> (cards 0-5 in two columns: 0 1 / 2 3 / 4 5).
    private int NextFree(int from, int step)
    {
        for (int i = 1; i <= TeamLineup.Positions; i++)
        {
            int c = ((from + step * i) % TeamLineup.Positions + TeamLineup.Positions) % TeamLineup.Positions;
            if (!Assigned(c)) return c;
        }
        return from;
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.Start) != 0)
        {
            CompletePartial();
            Finish();
            return true;
        }
        bool a = (pressed & PadBits.A) != 0, b = (pressed & PadBits.B) != 0;
        switch (Current)
        {
            case Stage.FormationQuestion:
            case Stage.SubstitutionQuestion:
                if ((pressed & (PadBits.Left | PadBits.Right)) != 0) Yes = !Yes;
                if (a)
                {
                    if (Current == Stage.FormationQuestion) Current = Yes ? Stage.Formations : Stage.SubstitutionQuestion;
                    else if (Yes) StartAssign();
                    else Current = Stage.Plan;
                    Yes = false;
                }
                else if (b)
                {
                    if (Current == Stage.FormationQuestion) Done?.Invoke(_start, Plan);
                    else { Current = Stage.FormationQuestion; Yes = false; }
                }
                break;
            case Stage.Formations:
                if ((pressed & PadBits.Up) != 0) Formation = (Formation + 2) % 3;
                if ((pressed & PadBits.Down) != 0) Formation = (Formation + 1) % 3;
                if (a || b) { Current = Stage.SubstitutionQuestion; Yes = false; }
                break;
            case Stage.Assign:
                if ((pressed & PadBits.Up) != 0) Card = NextFree(Card, -2);
                if ((pressed & PadBits.Down) != 0) Card = NextFree(Card, 2);
                if ((pressed & PadBits.Left) != 0) Card = NextFree(Card, -1);
                if ((pressed & PadBits.Right) != 0) Card = NextFree(Card, 1);
                if (a && !Assigned(Card))
                {
                    _characters[Position] = (byte)Card;
                    Position++;
                    if (Position == TeamLineup.Positions) { Current = Stage.Plan; PlanRow = 0; }
                    else Card = Assigned(_before[Position]) ? NextFree(Card, 1) : _before[Position];
                }
                else if (b)
                {
                    if (Position == 0) { _before.CopyTo(_characters, 0); Current = Stage.SubstitutionQuestion; Yes = false; }
                    else { Position--; Card = _characters[Position]; }
                }
                break;
            case Stage.Plan:
                if ((pressed & PadBits.Up) != 0) PlanRow = (PlanRow + PlanRows.Length - 1) % PlanRows.Length;
                if ((pressed & PadBits.Down) != 0) PlanRow = (PlanRow + 1) % PlanRows.Length;
                int change = (pressed & PadBits.Left) != 0 ? -1 : (pressed & PadBits.Right) != 0 ? 1 : 0;
                if (change != 0)
                {
                    int v = UiElement.Cycle(PlanValue(PlanRow), change, 3);
                    if (v != PlanValue(PlanRow)) PlanPicked |= 1 << PlanRow;          // E22.o
                    Plan = (byte)(Plan & ~(3 << 2 * PlanRow) | v << 2 * PlanRow);   // 05:9CEA: mask 9D07, value 9D08
                }
                if (a) Finish();
                else if (b) { Current = Stage.SubstitutionQuestion; Yes = false; }
                break;
        }
        return true;
    }

    private string NameOf(int character)
    {
        string id = T358Names.Id(_team, character);
        string name = Text[id];
        return name == id ? "" : name;                                          // no pack names: the number alone
    }

    /// <summary>E18.l: T358's menu object frames of 02/87 (type 5): the role labels GK, DF, MF, FW and a player's face (the head of the
    /// object's character).</summary>
    internal const int Face = 7;
    internal static readonly int[] LabelFrames = { 3, 4, 5, 6 };                // GK, DF, MF, FW (roles 0-3)

    /// <summary>E18.l: the hack's x of each role's objects on 02/87 (GK, DF, MF, FW) and the y of one / two players of a role (hack y).</summary>
    public static readonly int[] RoleX = { 48, 80, 120, 160 };
    internal static readonly int[][] RoleY = { new[] { 87 }, new[] { 63, 111 } };

    // E18.l: the questions as the hack's rows 3 and 16: the text from column 1, Да at column 24, Нет at 27, both white; the marker of the
    // active question between them, ▶ before the answer of the others (the hack's "Да▶Нет").
    private void Answers(int y)
    {
        Hit(183, y - 2, 69, 13, (click, x) =>
        {
            Yes = x < 211;
            if (click) Command(PadBits.A);
        });
    }

    private static void Question(UiCanvas canvas, int y, string text, bool active, bool yes, Strings t)
    {
        canvas.Text(8, y, "⚽ " + text, UiColors.Text);
        canvas.Text(192, y, t["tactics.yes"], UiColors.Text);
        canvas.Text(216, y, t["tactics.no"], UiColors.Text);
        int x = active && yes ? 184 : 208;
        if (active) canvas.Marker(x, y);
        else canvas.Text(208, y, "▶", UiColors.Text);
    }

    // The formation question, the board with the faces, the list.
    internal static void DrawBoard(UiCanvas canvas, int y) => Top.Board(canvas, y);

    private sealed class Top : UiElement
    {
        private readonly TacticsScreen _s;
        public Top(TacticsScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            if (_s.Current == Stage.FormationQuestion) _s.Answers(Y + 16);
            Question(canvas, Y + 16, t["tactics.formation"], _s.Current == Stage.FormationQuestion, _s.Yes, t);
            Board(canvas, Y + 32);
            int[] roles = Roles[_s.Formation];
            for (int role = 0; role < 4; role++)
            {
                List<int> at = Enumerable.Range(0, 6).Where(p => roles[p] == role).ToList();
                for (int i = 0; i < at.Count; i++)
                {
                    int position = at[i], hx = RoleX[role], hy = RoleY[at.Count - 1][i];
                    bool filling = _s.Current == Stage.Assign && position == _s.Position;
                    bool open = _s.Current == Stage.Assign && position > _s.Position;
                    int character = filling ? _s.Card : _s._characters[position];
                    _s.FieldSlot(position, open ? -1 : character, open ? "" : _s.NameOf(character), hx, hy);
                    if (canvas.Sprites)
                    {
                        // E14.r: while positions are filled, the later ones have no face yet.
                        if (!open) canvas.Objects.Add(new UiObject(T358SpriteImage.MenuType, Face, hx, hy - 7, _s.FaceTeam >= 0 ? _s.FaceTeam : _s._team, character));
                        canvas.Objects.Add(new UiObject(T358SpriteImage.MenuType, LabelFrames[role], hx, hy - 7));
                    }
                    else canvas.Text(hx - 24, hy - 11, t[RoleNames[role]], UiColors.Text);
                    if (filling) canvas.Marker(hx - 32, hy - 11);
                    byte human = _s._start.Controllers[position];
                    if (human != TeamLineup.Ai && human <= 12)
                    {
                        int number = _s.MatchTeam is int side ? TeamLineup.PositionNumber(side, position) : human;
                        canvas.Text(hx - 16, hy - 23, ((char)('①' + number - 1)).ToString() + (human == _s._start.Captain ? "Ⓒ" : ""), UiColors.Text);
                    }
                }
            }
            for (int f = 0; f < 3; f++)
            {
                int fy = Y + 72 + 16 * f;
                int index = f;
                if (_s.Current == Stage.Formations)
                    _s.Click(190, fy - 3, 64, 15, () => { _s.Formation = index; _s.Command(PadBits.A); });
                bool on = f == _s.Formation;
                canvas.Text(200, fy, FormationNames[f], UiColors.Text);
                if (on && _s.Current == Stage.Formations) canvas.Marker(192, fy);
                else if (on) canvas.Text(192, fy, "▶", UiColors.Text);
            }
        }

        // E18.l: the hack's board (02/87 background, tiles of row 1: white, green): 160 × 80 from (24, 32) with a 2-px white edge, the
        // halfway line at x 101, the goal box 26 wide from y 48 to 95, its side open from y 56 to 87.
        internal static void Board(UiCanvas canvas, int y)
        {
            const int x = 24;
            canvas.Fill(x, y, 160, 80, UiColors.Text);
            canvas.Fill(x + 2, y + 2, 156, 76, UiColors.Board);
            canvas.Fill(x + 77, y, 2, 80, UiColors.Text);
            canvas.Fill(x, y + 16, 26, 2, UiColors.Text);
            canvas.Fill(x, y + 62, 26, 2, UiColors.Text);
            canvas.Fill(x + 24, y + 16, 2, 8, UiColors.Text);
            canvas.Fill(x + 24, y + 56, 2, 8, UiColors.Text);
        }
    }

    // The substitution question and the six cards; the plan instead of them in the plan stage.
    private sealed class Bottom : UiElement
    {
        private readonly TacticsScreen _s;
        public Bottom(TacticsScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            if (_s.Current == Stage.Plan) { DrawPlan(canvas, t); return; }
            if (_s.Current == Stage.SubstitutionQuestion) _s.Answers(Y);
            Question(canvas, Y, t["tactics.substitutions"], _s.Current == Stage.SubstitutionQuestion, _s.Yes, t);
            canvas.Frame(16, Y + 16, 224, 80, UiColors.Text);                    // E18.l: 2 px, x 16..239, y 136..215
            canvas.Frame(17, Y + 17, 222, 78, UiColors.Text);
            bool assign = _s.Current == Stage.Assign;
            // Preview the selected card at the pending position. Swap its old occupant back into the
            // available pool so each shirt occurs once even while assignments are incomplete.
            Span<byte> preview = stackalloc byte[TeamLineup.Positions];
            if (assign && _s.MatchTeam != null) _s.FillOrder(preview, true);
            for (int c = 0; c < TeamLineup.Positions; c++)
            {
                // Cards are characters 0-5; outside the assignment their place is the position's (as before, E14.h.2).
                int character = assign ? c : _s._characters[c];
                int x = 32 + (c & 1) * 104, y = Y + 24 + (c >> 1) * 24;
                PlayerCard card = _s._card(character);
                bool used = assign && _s.Assigned(character);
                _s.SlotAt(Area.Card, c, character, _s.NameOf(character), x - 9, y - 3, 100, 21);
                if (assign && !used) _s.Hit(x - 9, y - 3, 100, 21, (click, _) =>
                {
                    _s.Card = character;
                    if (click) _s.Command(PadBits.A);
                });
                int number = _s.MatchTeam is int side ? TeamLineup.PositionNumber(side, assign ? preview.IndexOf((byte)character) : c)
                    : Teams.Number(_s._team, character);
                // E18.l: the number in the hack's square (white, the digit cut out), the name white; the stats a row lower: HP and the
                // speed white, the strength blue, the behaviour icon in its colour.
                canvas.Text(x, y, number is >= 1 and <= 6 ? ((char)('❶' + number - 1)).ToString() : number.ToString(), used ? UiColors.Dim : UiColors.Text);
                canvas.Text(x + 16, y, _s.NameOf(character), used ? UiColors.Dim : UiColors.Text);
                canvas.Text(x + 8, y + 8, card.Hp.ToString(), used ? UiColors.Dim : UiColors.Text);
                canvas.Text(x + 32, y + 8, card.Strength.ToString("00"), used ? UiColors.Dim : UiColors.Stat);
                canvas.Text(x + 56, y + 8, card.SpeedLetter.ToString(), used ? UiColors.Dim : UiColors.Text);
                (string icon, byte colour) = card.BehaviourIcon switch
                {
                    "★" => ("★", UiColors.Star),
                    "×" => (T358Font.CardCross, UiColors.Cross),
                    "♥" => ("♥", UiColors.Heart),
                    _ => (card.BehaviourIcon, UiColors.Question),
                };
                canvas.Text(x + 72, y + 8, icon, used ? UiColors.Dim : colour);
                if (assign && c == _s.Card) canvas.Marker(x - 8, y);
            }
        }
        private void DrawPlan(UiCanvas canvas, Strings t)
        {
            canvas.Text(8, Y, "⚽ " + t["plan.title"], UiColors.Text);
            for (int row = 0; row < PlanRows.Length; row++)
            {
                int y = Y + 14 + 22 * row;
                bool on = row == _s.PlanRow;
                canvas.Centred(y, t[PlanRows[row][0]], on ? UiColors.Text : UiColors.Other);
                for (int v = 0; v < 3; v++)
                {
                    int x = 24 + 72 * v;
                    int line = row, value = v;
                    _s.Hit(x - 6, y + 9, 72, 12, (click, _) =>
                    {
                        _s.PlanRow = line;
                        if (click && value != _s.PlanValue(line))
                            _s.Command(value == (_s.PlanValue(line) + 1) % 3 ? PadBits.Right : PadBits.Left);
                    });
                    bool chosen = _s.PlanValue(row) == v;
                    bool picked = chosen && (_s.PlanPicked >> row & 1) != 0;
                    canvas.Text(x, y + 10, t[PlanRows[row][v + 1]], picked ? UiColors.Picked : chosen ? UiColors.Text : UiColors.Dim);
                    if (picked) canvas.PickedMark(x, y + 10, t[PlanRows[row][v + 1]]);   // E22.o
                    if (on && chosen) canvas.Marker(x - 8, y + 10);
                }
            }
        }
    }
}
