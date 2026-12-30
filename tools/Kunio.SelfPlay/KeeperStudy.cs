using Kunio.Game.Core;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

// Offline counterfactual only. Replay up to a recorded catch using fresh
// controllers, then change only the keeper's post-contact energy in the copy.
// Neither the experiment nor its result is an input to a coach.
internal sealed class KeeperStudy(SkillAudit.Catch contact, bool restore)
{
    internal const int Window = 600;
    public bool Matched { get; private set; }
    public SkillAudit.Goal? Next { get; private set; }

    internal record Pair(ushort Seed, int Side, string Opponent, SkillAudit.Catch Contact, bool First,
        SkillAudit.Goal? Actual, SkillAudit.Goal? Restored)
    {
        public bool Scored => Actual?.Side == Side;
        public bool WithoutCost => Restored?.Side == Side;
    }

    internal static Pair[] Compare(IEnumerable<Result> games, CoachPlan current, CoachPlan previous)
    {
        var jobs = games.SelectMany(g => g.Game.Skills.Costs.Where(c => c.Side == g.Side)
            .Select((c, i) => (Game: g, Catch: c, First: i == 0))
            .Where(item => item.First || item.Catch.Targeted)).ToArray();
        var pairs = new Pair[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, index =>
        {
            var (g, c, first) = jobs[index];
            var game = g.Game;
            bool cpu = g.Opponent != "seven";
            var other = cpu ? CoachPlan.Initial : previous;
            SkillAudit.Goal? Run(bool restore) => game.CompareCatch(g.Side == 0 ? current : other,
                g.Side == 1 ? current : other, cpu ? 1 - g.Side : -1, c, restore);
            var goal = game.Skills.Goals.FirstOrDefault(e => e.Half == c.Half &&
                e.Step > c.Step && e.Step <= c.Step + Window);
            if (Run(false) != goal) throw new InvalidOperationException("The unchanged continuation diverged.");
            pairs[index] = new Pair(game.Seed, g.Side, g.Opponent, c, first, goal, Run(true));
        });
        return pairs;
    }

    internal bool Complete(ClassicMatch match, SkillAudit audit, int step)
    {
        if (step < contact.Step) return false;
        if (step == contact.Step)
        {
            if (!audit.Costs.Contains(contact) || ClassicMatch.Hash(match.Ram).ToString("X16") != contact.Hash)
                throw new InvalidOperationException($"Expected {contact}, saw {audit.Costs.LastOrDefault()} at {step}.");
            int keeper = ClassicFieldState.PlayerCount - 1 - contact.Side;
            var state = match.SaveState();
            if (new ClassicMatchState(state).Health(keeper) != contact.After || contact.After >= contact.Before)
                throw new InvalidOperationException("Invalid keeper cost.");
            if (restore) new ClassicMatchEditor(state).SetHealth(keeper, checked((byte)contact.Before));
            // LoadState resets ClassicMatch.Steps, hence the separate audit clock.
            match.LoadState(state);
            if (!state.AsSpan().SequenceEqual(match.SaveState())) throw new InvalidOperationException("Study snapshot mismatch.");
            Matched = true;
        }
        else if (audit.Goals.LastOrDefault() is { } goal && goal.Step == step)
        {
            Next = goal;
            return true;
        }
        return step >= contact.Step + Window || match.HalfBreak || match.Over;
    }
}
