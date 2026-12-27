using Kunio.Game.Core;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

// The referee follows actual centre shots and the next uninterrupted rebound.
// Player, marker and runner are engine objects, not changing shirt numbers.
internal sealed class TeamworkAudit
{
    internal sealed class Play(int shooter, int step, int frame, int gap, int lateral, bool screen, bool run)
    {
        public int Shooter { get; } = shooter;
        public int Marker => 2 + (Shooter & 1);
        public int Runner => Shooter ^ 4;
        public int Step { get; } = step;
        public int Frame { get; } = frame;
        public int KeeperGap { get; } = gap;
        public int Lateral { get; } = lateral;
        public bool Screen { get; } = screen;
        public bool Run { get; } = run;
        public int DivePad { get; set; } = -1;
        public int Dive { get; set; } = -1;
        public int Drill { get; set; } = -1;
        public int JumpPad { get; set; } = -1;
        public int StrikePad { get; set; } = -1;
        public int Return { get; set; } = -1;
        public bool Aerial { get; set; }
        public bool Close => KeeperGap < 44 && Lateral < 14;
        public bool Timed => DivePad >= Step && Dive >= DivePad && Dive - DivePad <= 6;
        public bool Trio => Aerial && Run && (Close || Dive >= 0 || Drill >= 0);
    }

    public List<Play>[] Attacks { get; } = [[], []];
    private readonly Play?[] _open = new Play?[2];
    private readonly ShotAudit.Attempt?[] _initial = new ShotAudit.Attempt?[2];
    private readonly int[] _movement = new int[2];
    private static int X(ReadOnlySpan<byte> ram, int o) => ram[0x314 + o] | ram[0x327 + o] << 8;
    private static int Y(ReadOnlySpan<byte> ram, int o) => ram[0x34D + o] | ram[0x360 + o] << 8;

    public void Observe(ReadOnlySpan<byte> ram, CoachTeam[] coaches, ShotAudit audit, List<MatchFact> facts,
        int frame, List<(int Index, int Object, string Move)> highlights)
    {
        void Mark(int obj, string title)
        {
            if (frame >= 0) highlights.Add((frame, obj, title));
        }
        int step = audit.Step;
        for (int s = 0; s < 2; s++)
        {
            int striker = 2 + s, keeper = 11 - s;
            int move = ram[0x459 + striker] & 127;
            bool began = move != _movement[s];
            _movement[s] = move;
            var first = _initial[s];
            var play = _open[s];
            var last = audit.Shots[s].Count == 0 ? null : audit.Shots[s][^1];
            if (play != null && first != null && step > first.EndStep && first.Outcome == "parry" &&
                step <= first.EndStep + 40 && ram[0x559] + 1 == first.Half)
            {
                if (coaches[s].Intent(play.Runner / 2) == CoachIntent.ReturnJump) play.JumpPad = step;
                if (coaches[s].Intent(play.Runner / 2) == CoachIntent.ReturnStrike) play.StrikePad = step;
                foreach (var fact in facts)
                {
                    if (fact.Action is MatchAction.Shot or MatchAction.PassShot && fact.Player == play.Runner &&
                        first.NextPlayer == play.Runner && last is { FollowUp: true } && last.Step == step)
                    {
                        play.Return = step;
                        play.Aerial = last.Z > 0;
                        if (play.Aerial) Mark(play.Runner, "Центровой добивает в воздухе");
                    }
                    if (fact.Action is MatchAction.Pass or MatchAction.Shot or MatchAction.PassShot or MatchAction.Goal ||
                        fact.Action == MatchAction.Contact && fact.Player != play.Runner)
                    {
                        _open[s] = null;
                        break;
                    }
                }
            }
            else if (first != null && step > first.EndStep) _open[s] = null;

            if (last != null && last.Step == step)
            {
                _open[s] = null;
                if (last.Player / 2 is 0 or 2)
                {
                    int runner = 2 - last.Player / 2;
                    var row = new Play(last.Player, step, frame, Math.Abs(X(ram, keeper) - X(ram, striker)),
                        Math.Abs(Y(ram, keeper) - Y(ram, striker)), coaches[s].Intent(1) == CoachIntent.DrawKeeper,
                        coaches[s].Intent(runner) == CoachIntent.SupportRun);
                    Attacks[s].Add(row);
                    _open[s] = row;
                    _initial[s] = last;
                    if (row.Screen && row.Close) Mark(striker, "Нападающий у вратаря");
                    if (row.Run) Mark(row.Runner, "Рывок под отскок");
                }
            }
            if (_open[s] is not { } current || step > _initial[s]!.EndStep) continue;
            if (coaches[s].Intent(1) == CoachIntent.TimedDive) current.DivePad = step;
            if (!began || move is not (0x31 or 0x4A) ||
                Math.Abs(X(ram, keeper) - X(ram, striker)) > 52 || Math.Abs(Y(ram, keeper) - Y(ram, striker)) > 20) continue;
            if (move == 0x31)
            {
                if (current.Dive >= 0) continue;
                current.Dive = step;
                if (current.Timed) Mark(striker, "Нырок под удар партнёра");
            }
            else current.Drill = step;
        }
    }
}
