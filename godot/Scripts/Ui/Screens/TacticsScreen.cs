using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.h.2: the tactics screen of the locker room, as T358's 02/87 (tasks/E14-new-ui/h-lineup-screen/NOTES.md), the original's 02/07
/// restyled: "⚽ Сменить расстановку? Да Нет" over the field with the positions and the list 2—1—2 / 1—2—2 / 2—2—1; "⚽ Сделать замены?
/// Да Нет" over six player cards (number and name; HP, strength, speed letter, behaviour icon: <see cref="PlayerCards"/>).
/// <list type="number">
/// <item>Change the formation? Left/right Да/Нет, A: Да opens the list (up/down, A takes it), Нет goes on.</item>
/// <item>Make substitutions? Да opens the cards: A marks one, A on another swaps the two characters' positions; Нет (or Start anywhere)
/// ends with <see cref="Done"/>.</item>
/// <item>B goes one step back; on the first question it ends.</item>
/// </list>
/// A card's place is a position (slot 0-5): the card shows the character playing there. Only the team's captain steers.
/// </summary>
public sealed class TacticsScreen : UiScreen
{
    public enum Stage { FormationQuestion, Formations, SubstitutionQuestion, Cards }

    /// <summary>Roles of positions 0-5 by formation (01:BD00, research/notes/T358-LINEUP.md): 0 GK, 1 DF, 2 MF, 3 FW.</summary>
    public static readonly int[][] Roles =
    {
        new[] { 2, 3, 3, 1, 1, 0 },                                             // 2-1-2: MF FW FW DF DF GK
        new[] { 2, 3, 3, 2, 1, 0 },                                             // 1-2-2: MF FW FW MF DF GK
        new[] { 2, 3, 2, 1, 1, 0 },                                             // 2-2-1: MF FW MF DF DF GK
    };

    private static readonly string[] RoleNames = { "GK", "DF", "MF", "FW" };
    private static readonly string[] FormationNames = { "2—1—2", "1—2—2", "2—2—1" };

    private readonly int _team;
    private readonly Func<int, PlayerCard> _card;
    private readonly byte[] _characters;
    private readonly TeamLineup _start;

    /// <param name="team">T358 team id (names <see cref="T358Names.Id"/>, numbers <see cref="Teams.Number"/>).</param>
    /// <param name="card">The card of a character 0-5.</param>
    public TacticsScreen(Strings text, int team, TeamLineup lineup, Func<int, PlayerCard> card, int pad) : base(text)
    {
        _start = lineup ?? throw new ArgumentNullException(nameof(lineup));
        _card = card ?? throw new ArgumentNullException(nameof(card));
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _team = team;
        _characters = lineup.Characters.ToArray();
        Formation = (int)lineup.Formation;
        Owners = 1 << pad;
        Init();
    }

    public Stage Current { get; private set; }

    /// <summary>Да (true) or Нет under the cursor of the current question.</summary>
    public bool Yes { get; private set; }

    public int Formation { get; private set; }

    /// <summary>Position 0-5 under the card cursor; <see cref="Marked"/> the one chosen first, or -1.</summary>
    public int Card { get; private set; }
    public int Marked { get; private set; } = -1;

    /// <summary>The character of each position now.</summary>
    public ReadOnlySpan<byte> Characters => _characters;

    /// <summary>The screen is closed: the line-up with the choices (the controllers and captain unchanged).</summary>
    public event Action<TeamLineup>? Done;

    public TeamLineup ToLineup() => new((Formation)Formation, _characters, _start.Controllers, _start.Captain);

    protected override void Build()
    {
        Elements.Add(new Top(this) { Y = 0 });
        Elements.Add(new Bottom(this) { Y = 104 });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.Start) != 0) { Done?.Invoke(ToLineup()); return true; }
        bool a = (pressed & PadBits.A) != 0, b = (pressed & PadBits.B) != 0;
        switch (Current)
        {
            case Stage.FormationQuestion:
            case Stage.SubstitutionQuestion:
                if ((pressed & (PadBits.Left | PadBits.Right)) != 0) Yes = !Yes;
                if (a)
                {
                    if (Current == Stage.FormationQuestion) Current = Yes ? Stage.Formations : Stage.SubstitutionQuestion;
                    else if (Yes) { Current = Stage.Cards; Marked = -1; }
                    else Done?.Invoke(ToLineup());
                    Yes = false;
                }
                else if (b)
                {
                    if (Current == Stage.FormationQuestion) Done?.Invoke(ToLineup());
                    else { Current = Stage.FormationQuestion; Yes = false; }
                }
                break;
            case Stage.Formations:
                if ((pressed & PadBits.Up) != 0) Formation = (Formation + 2) % 3;
                if ((pressed & PadBits.Down) != 0) Formation = (Formation + 1) % 3;
                if (a || b) { Current = Stage.SubstitutionQuestion; Yes = false; }
                break;
            case Stage.Cards:
                // Cards in two columns of three: positions 0, 2, 4 on the left, 1, 3, 5 on the right (T358's order 1 2 / 3 4 / 5 6).
                if ((pressed & PadBits.Up) != 0) Card = (Card + 4) % 6;
                if ((pressed & PadBits.Down) != 0) Card = (Card + 2) % 6;
                if ((pressed & (PadBits.Left | PadBits.Right)) != 0) Card ^= 1;
                if (a)
                {
                    if (Marked < 0) Marked = Card;
                    else
                    {
                        (_characters[Marked], _characters[Card]) = (_characters[Card], _characters[Marked]);
                        Marked = -1;
                    }
                }
                else if (b)
                {
                    if (Marked >= 0) Marked = -1;
                    else { Current = Stage.SubstitutionQuestion; Yes = false; }
                }
                break;
        }
        return true;
    }

    private string Name(int position)
    {
        int character = _characters[position];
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
                    string number = Teams.Number(_s._team, _s._characters[at[i]]).ToString();
                    canvas.Text(x + columns[role], py, RoleNames[role], UiColors.Text);
                    canvas.Text(x + columns[role] + 4, py + 9, number, 0x0F);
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

    // The substitution question and the six cards.
    private sealed class Bottom : UiElement
    {
        private readonly TacticsScreen _s;
        public Bottom(TacticsScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            Question(canvas, Y, t["tactics.substitutions"], _s.Current == Stage.SubstitutionQuestion, _s.Yes, t);
            canvas.Frame(16, Y + 12, 224, 96, UiColors.Text);
            for (int p = 0; p < 6; p++)
            {
                int x = 32 + (p & 1) * 104, y = Y + 20 + (p >> 1) * 28;
                int character = _s._characters[p];
                PlayerCard c = _s._card(character);
                byte colour = p == _s.Marked ? UiColors.Used : UiColors.Text;
                canvas.Text(x, y, $"{Teams.Number(_s._team, character)} {_s.Name(p)}", colour);
                canvas.Text(x + 8, y + 9, $"{c.Hp} {c.Strength:00} {c.SpeedLetter} {c.BehaviourIcon}", UiColors.Other);
                if (_s.Current == Stage.Cards && p == _s.Card) canvas.Text(x - 10, y, "▶", UiColors.Text);
            }
        }
    }
}
