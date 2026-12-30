using Kunio.Game.Core;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

// The referee samples contact costs after pad decisions. Never pass this information
// back to the controller. A delta may include simultaneous player contact.
internal sealed class SkillAudit
{
    internal record Catch(int Side, int Half, int Step, int Frame, int Shooter, string Kind,
        int Before, int After, bool Targeted, string Hash);
    internal record Goal(int Side, int Half, int Step);
    internal record Link(int Player, int Step, int Frame, string Name);
    public List<Catch> Costs { get; } = [];
    public List<Goal> Goals { get; } = [];
    public List<Link> Links { get; } = [];
    private readonly int[] _jump = new int[12], _high = new int[12], _follow = new int[12];
    internal sealed class Counts
    {
        public Dictionary<string, int> Starts { get; } = [];
        public Dictionary<string, int> Choices { get; } = [];
        public Dictionary<string, int> Catches { get; } = [];
        public int CoveredShots { get; set; }
        public int CoverOnSuper { get; set; }
        public int CoverBlocks { get; set; }
        public int TestsReleased { get; set; }
        public int TestsScored { get; set; }
        public int TestsCaught { get; set; }
        public int TestsCost { get; set; }
        public int TestsCostNormal { get; set; }
        public int TestsCostSuper { get; set; }
        public int SpentCatches { get; set; }
        public int SpentLoss { get; set; }
    }

    public Counts[] Teams { get; } = [new(), new()];
    private readonly int[] _moves = new int[12], _hp = new int[2];
    private readonly bool[] _spent = new bool[2];
    private readonly int[] _testStep = [-100, -100], _shooter = [-1, -1];
    private readonly ShotAudit.Attempt?[] _tested = new ShotAudit.Attempt?[2], _screened = new ShotAudit.Attempt?[2];
    private int _step;
    private static void Add(Dictionary<string,int> map, string key) => map[key] = map.GetValueOrDefault(key) + 1;

    public void Before(ReadOnlySpan<byte> ram, CoachTeam[] coaches, ShotAudit audit)
    {
        var state = new ClassicMatchState(ram);
        for (int s = 0; s < 2; s++)
        {
            _hp[s] = state.Health(10 + s);
            _spent[s] = coaches[s].LooksSpent;
            for (int p = 0; p < 6; p++)
            {
                var choice = coaches[s].Intent(p);
                if (choice == CoachIntent.None) continue;
                Add(Teams[s].Choices, choice.ToString());
                int obj = 2 * p + s;
                if (choice == CoachIntent.JumpShot) _jump[obj] = audit.Step + 1;
                if (choice == CoachIntent.MeetReturn) _follow[obj] = audit.Step + 1;
                if (choice == CoachIntent.TestKeeper)
                {
                    _testStep[s] = _step;
                    _shooter[s] = 2 * p + s;
                }
                if (choice == CoachIntent.GuardPost && audit.Shots[1-s].LastOrDefault() is { Outcome: "pending" } shot &&
                    _screened[s] != shot)
                {
                    _screened[s] = shot;
                    Teams[s].CoveredShots++;
                    if (shot.Kind == "super") Teams[s].CoverOnSuper++;
                }
            }
        }
    }

    public void After(ReadOnlySpan<byte> ram, List<MatchFact> facts, ShotAudit audit, int frame,
        List<(int Index, int Object, string Move)> highlights)
    {
        var state = new ClassicMatchState(ram);
        foreach (var fact in facts)
        {
            if (fact.Action == MatchAction.Goal && fact.Detail is 0 or 1)
                Goals.Add(new Goal(fact.Detail, state.Scoreboard.Half, audit.Step));
            if (fact.Action == MatchAction.Goal && fact.Detail is 0 or 1 &&
                _tested[fact.Detail] is { Outcome: "goal" } scored && scored.EndStep == audit.Step)
                Teams[fact.Detail].TestsScored++;
        }
        if (!state.OnField || state.Flags != 0)
        {
            _shooter[0] = _shooter[1] = -1;
            Array.Clear(_high);
            Array.Clear(_jump);
            Array.Clear(_follow);
            return;
        }
        void Mark(int obj, string label)
        {
            if (frame >= 0) highlights.Add((frame, obj, label));
        }
        void LinkMove(int obj, string label)
        {
            Links.Add(new Link(obj, audit.Step, frame, label));
            Mark(obj, label);
        }
        for (int obj = 0; obj < 12; obj++)
        {
            int move = state.Movement(obj) & 127;
            if (_moves[obj] == move) continue;
            _moves[obj] = move;
            if (move == 0x57) _high[obj] = audit.Step;
            string? name = move switch
            {
                0x2F => "Уклонение", 0x58 => "Колено", 0x48 or 0x4C => "Удар с лёта",
                0x5C => "Вертушка", 0x4A or 0x4E => "Сверло", 0x57 => "Высокий прыжок",
                0x5B => "Крутышка", _ => null
            };
            if (name == null) continue;
            Add(Teams[obj & 1].Starts, name);
            Mark(obj, name);
        }
        foreach (var fact in facts)
        {
            int obj = fact.Player, s = obj & 1;
            if (fact.Action is MatchAction.Shot or MatchAction.PassShot && (uint)obj < 12)
            {
                var shot = audit.Shots[s][^1];
                if (_jump[obj] > 0 && audit.Step - _jump[obj] <= 20 && shot.Z > 0)
                    LinkMove(obj, _high[obj] > 0 && audit.Step - _high[obj] <= 32
                        ? "Высокий прыжок и удар" : "Сближение и удар в прыжке");
                if (_follow[obj] > 0 && audit.Step - _follow[obj] <= 20 && shot.FollowUp)
                    LinkMove(obj, "Добивание с отскока");
                _jump[obj] = _follow[obj] = _high[obj] = 0;
            }
            if (fact.Action == MatchAction.Pass && (uint)obj < 12)
                _jump[obj] = _follow[obj] = _high[obj] = 0;
            if (fact.Action is MatchAction.Shot or MatchAction.PassShot && obj == _shooter[s] &&
                _step - _testStep[s] <= 24)
            {
                _tested[s] = audit.Shots[s][^1];
                _shooter[s] = -1;
                Teams[s].TestsReleased++;
                Mark(obj, "Проверка вратаря");
            }
            if (fact.Action != MatchAction.Contact || (uint)obj >= 12) continue;
            var attempt = audit.Shots[1-s].LastOrDefault();
            if (attempt?.Other != obj || attempt?.EndStep != audit.Step) attempt = null;
            if (obj / 2 == 4 && attempt != null && _screened[s] == attempt && attempt.Outcome == "block")
            {
                Teams[s].CoverBlocks++;
                Mark(obj, "Страховка ворот");
            }
            if (obj < 10 || fact.Detail != 0x0F) continue;
            int loss = _hp[s] - state.Health(obj);
            string kind = attempt?.Kind ?? "other";
            string cost = _hp[s] == 0 ? "empty" : loss > 0 ? "loss" : "stable";
            Add(Teams[s].Catches, kind + "." + cost);
            if (loss > 0 && attempt is { Outcome: "catch" })
                Costs.Add(new Catch(1-s, attempt.Half, audit.Step, frame, attempt.Player, kind,
                    _hp[s], _hp[s] - loss, _tested[1-s] == attempt, ClassicMatch.Hash(ram).ToString("X16")));
            if (_spent[s] && _hp[s] > 0 && kind == "normal")
            {
                Teams[s].SpentCatches++;
                if (loss > 0) Teams[s].SpentLoss++;
                else Mark(obj, "Ловля без потери сил");
            }
            if (attempt != null && _tested[1-s] == attempt)
            {
                Teams[1-s].TestsCaught++;
                if (loss > 0)
                {
                    Teams[1-s].TestsCost++;
                    if (attempt.Kind == "normal") Teams[1-s].TestsCostNormal++;
                    if (attempt.Kind == "super") Teams[1-s].TestsCostSuper++;
                    Mark(obj, "Ловля с потерей сил");
                }
            }
        }
        int carrier = state.Fields.Carrier;
        if (carrier >= 0)
            for (int obj = 0; obj < 12; obj++)
                if (obj != carrier) _jump[obj] = _follow[obj] = _high[obj] = 0;
        _step++;
    }
}
