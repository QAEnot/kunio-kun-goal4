using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Lobbies;

namespace Kunio.Game.Net.Simulation
{
    /// <summary>One input producer per live half, on the local host or authoritative server only.
    /// Rollback, spectators and replays consume the resulting twelve ordinary pad bytes.</summary>
    public sealed class BotPads
    {
        private readonly List<(CoachTeam Team, int Positions)> _coaches = new List<(CoachTeam, int)>();
        private readonly CoachTeam?[] _selectors = new CoachTeam?[2];
        private readonly HumanControl _bots = new HumanControl();
        private readonly PrimePenalties _penalties;

        private static CoachPlan Plan(BotSpeed speed) => speed switch
        {
            BotSpeed.Normal => CoachPlan.Initial,
            BotSpeed.Medium => CoachPlan.Pressing,
            BotSpeed.Hard => CoachPlan.Teamwork,
            BotSpeed.R5 => CoachPlan.Defence,
            BotSpeed.Prime => CoachPlan.Trained,
            _ => throw new ArgumentOutOfRangeException(nameof(speed))
        };

        private static MatchConfig SetTeam(MatchConfig config, int team, TeamLineup pick) =>
            ConfigEdit.Lineup(config, team, new TeamLineup(pick.Formation, pick.Characters, config.Lineup(team).Controllers, 0));

        // Keep the captain's formation and character choices on any team with human players.
        public static MatchConfig Opening(MatchConfig config, TeamRecord[] records)
        {
            for (int team = 0; team < 2; team++)
                if (config.AllPrime(team) && config.Humans(team) == 0)
                    config = SetTeam(config, team, CoachLineup.Pick(records[team ^ config.HostTeam], config.Team(team), team, 0, true));
            return config;
        }

        public BotPads(MatchConfig config, TeamRecord[] records, ReadOnlySpan<byte> ram)
        {
            _penalties = new PrimePenalties(config.ViewRule);
            if (config.Mode != MatchMode.Minibattle) return;
            // Recover the actual on-field sheets, including captain edits and server recovery.
            var lineups = new TeamLineup[2];
            for (int side = 0; side < 2; side++)
            {
                int team = side ^ config.HostTeam;
                var sheet = config.Lineup(team);
                var active = new ClassicTeamState(ram, side);
                var characters = new byte[TeamLineup.Positions];
                for (int p = 0; p < characters.Length; p++)
                    characters[p] = (byte)(active.RosterIndex(p) % TeamLineup.Positions);
                lineups[side] = new TeamLineup(active.Formation, characters, sheet.Controllers, sheet.Captain);
            }

            // Observe the entire side once per distinct strategy. Only write the positions
            // assigned to it. Include occupied positions so a disconnect needs no rebuild.
            for (int side = 0; side < 2; side++)
            {
                int team = side ^ config.HostTeam;
                var positions = new Dictionary<BotSpeed, int>();
                for (int p = 0; p < TeamLineup.Positions; p++)
                {
                    var level = config.BotAt(team, p);
                    positions.TryGetValue(level, out int mask);
                    positions[level] = mask | (1 << p);
                }
                foreach (var pair in positions)
                {
                    var coach = new CoachTeam(side, records[side], config.Team(team), lineups[side], Plan(pair.Key), config.ViewRule);
                    coach.Scout(records[side ^ 1], config.Team(team ^ 1), lineups[side ^ 1]);
                    _coaches.Add((coach, pair.Value));
                    if (config.AllPrime(team)) _selectors[side] = coach;
                }
            }
        }

        public MatchConfig Break(MatchConfig config, ReadOnlySpan<byte> ram)
        {
            for (int team = 0; team < 2; team++)
                if (config.AllPrime(team) && config.Humans(team) == 0 && _selectors[team ^ config.HostTeam] is { } coach)
                    config = SetTeam(config, team, coach.Break(ram));
            return config;
        }

        public void Play(MatchRules rules, ReadOnlySpan<byte> ram, HumanControl humans, Span<byte> inputs, bool paused)
        {
            if (inputs.Length != HumanControl.Humans) throw new ArgumentException("Expected 12 controller bytes.", nameof(inputs));
            _bots.Clear();
            using (BotControls.ForStep(rules, ram, humans))
                for (int h = 1; h <= HumanControl.Humans; h++)
                    if (humans.IsBotPad(h))
                    {
                        _bots.SetObject(h, humans.Object(h));
                        inputs[h - 1] = 0;
                    }
            if (paused || !_bots.Active) return;
            var image = new ClassicMatchState(ram);
            bool series = image.Shootout;
            if (!series || image.Subscreen > 2)
                foreach (var coach in _coaches) coach.Team.Play(ram, _bots, inputs, coach.Positions);
            _penalties.Play(ram, humans, _bots, inputs, series);
        }
    }
}
