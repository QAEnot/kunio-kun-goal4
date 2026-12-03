using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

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

    private static readonly string[] RoleNames = { "tactics.role.gk", "tactics.role.df", "tactics.role.mf", "tactics.role.fw" };   // E15.c
    private static readonly string[] FormationNames = { "2—1—2", "1—2—2", "2—2—1" };

    private readonly int _team;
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
    public int PlanValue(int row) { int v = Plan >> (2 * row) & 3; return v == 3 ? 0 : v; }

    /// <summary>The screen is closed: the line-up with the choices (the controllers and captain unchanged) and the tactics byte.</summary>
    public event Action<TeamLineup, byte>? Done;

    public TeamLineup ToLineup() => new((Formation)Formation, _characters, _start.Controllers, _start.Captain);

    protected override void Build()
    {
        Elements.Add(new Top(this) { Y = 0 });
        Elements.Add(new Bottom(this) { Y = 104 });
    }

    private void Finish() => Done?.Invoke(ToLineup(), Plan);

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
            if (Current == Stage.Assign) _before.AsSpan(Position).CopyTo(_characters.AsSpan(Position));   // unfilled positions as before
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
                    int v = Math.Clamp(PlanValue(PlanRow) + change, 0, 2);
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

    private static void Question(UiCanvas canvas, int y, string text, bool active, bool yes, Strings t)
    {
        canvas.Text(8, y, "⚽ " + text, UiColors.Text);
        string da = t["tactics.yes"], net = t["tactics.no"];
        int x = 256 - 8 - UiCanvas.Measure(da + " " + net) - 8;
        canvas.Text(x + 8, y, da, active && yes ? UiColors.Text : UiColors.Other);
        int xn = x + 8 + UiCanvas.Measure(da + " ");
        canvas.Text(xn, y, net, active && !yes ? UiColors.Text : UiColors.Other);
        if (active) canvas.Text(yes ? x : xn - 8, y, "▶", UiColors.Text);
    }

    // The formation question, the field with the positions, the list.
    private sealed class Top : UiElement
    {
        private readonly TacticsScreen _s;
        public Top(TacticsScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            Question(canvas, Y, t["tactics.formation"], _s.Current == Stage.FormationQuestion, _s.Yes, t);
            int x = 16, y = Y + 12, w = 160, h = 84;
            canvas.Fill(x, y, w, h, 0x2A);
            canvas.Frame(x, y, w, h, UiColors.Text);
            canvas.Fill(x + w / 2, y, 1, h, UiColors.Text);
            canvas.Frame(x, y + h / 2 - 16, 16, 32, UiColors.Text);
            int[] roles = Roles[_s.Formation];
            int[] columns = { 4, 36, 84, 124 };
            for (int role = 0; role < 4; role++)
            {
                List<int> at = Enumerable.Range(0, 6).Where(p => roles[p] == role).ToList();
                for (int i = 0; i < at.Count; i++)
                {
                    int py = y + h * (i + 1) / (at.Count + 1) - 8;
                    int position = at[i];
                    bool filling = _s.Current == Stage.Assign && position == _s.Position;
                    bool open = _s.Current == Stage.Assign && position > _s.Position;
                    // E14.r: while positions are filled, the one being filled is marked and the later ones have no number yet.
                    string number = open ? "?" : Teams.Number(_s._team, filling ? _s.Card : _s._characters[position]).ToString();
                    canvas.Text(x + columns[role], py, _s.Text[RoleNames[role]], filling ? UiColors.Used : UiColors.Text);
                    canvas.Text(x + columns[role] + 4, py + 9, number, filling ? UiColors.Used : (byte)0x0F);
                }
            }
            for (int f = 0; f < 3; f++)
            {
                int fy = Y + 40 + 16 * f;
                bool on = f == _s.Formation;
                canvas.Text(192, fy, FormationNames[f], on ? UiColors.Text : UiColors.Other);
                if (on) canvas.Text(184, fy, "▶", _s.Current == Stage.Formations ? UiColors.Text : UiColors.Other);
            }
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
            Question(canvas, Y, t["tactics.substitutions"], _s.Current == Stage.SubstitutionQuestion, _s.Yes, t);
            canvas.Frame(16, Y + 12, 224, 96, UiColors.Text);
            bool assign = _s.Current == Stage.Assign;
            for (int c = 0; c < TeamLineup.Positions; c++)
            {
                // Cards are characters 0-5; outside the assignment their place is the position's (as before, E14.h.2).
                int character = assign ? c : _s._characters[c];
                int x = 32 + (c & 1) * 104, y = Y + 20 + (c >> 1) * 28;
                PlayerCard card = _s._card(character);
                bool used = assign && _s.Assigned(character);
                byte colour = used ? UiColors.Dim : UiColors.Text;
                canvas.Text(x, y, $"{Teams.Number(_s._team, character)} {_s.NameOf(character)}", colour);
                canvas.Text(x + 8, y + 9, $"{card.Hp} {card.Strength:00} {card.SpeedLetter} {card.BehaviourIcon}", used ? UiColors.Dim : UiColors.Other);
                if (assign && c == _s.Card) canvas.Text(x - 10, y, "▶", UiColors.Text);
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
                    bool chosen = _s.PlanValue(row) == v;
                    canvas.Text(x, y + 10, t[PlanRows[row][v + 1]], chosen ? UiColors.Text : UiColors.Dim);
                    if (on && chosen) canvas.Text(x - 10, y + 10, "▶", UiColors.Text);
                }
            }
        }
    }
}
