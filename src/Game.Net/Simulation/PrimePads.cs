using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Lobbies;

namespace Kunio.Game.Net.Simulation
{
    /// <summary>One input producer per live half, on the local host or authoritative server only.
    /// Rollback, spectators and replays consume the resulting twelve ordinary pad bytes.</summary>
    public sealed class PrimePads
    {
        private readonly CoachTeam?[] _coaches = new CoachTeam?[2];
        private readonly HumanControl _bots = new HumanControl();
        private readonly PrimePenalties _penalties;

        public static bool Enabled(MatchConfig config) => config.UsesPrime;

        private static MatchConfig SetTeam(MatchConfig config, int team, TeamLineup pick) =>
            ConfigEdit.Lineup(config, team, new TeamLineup(pick.Formation, pick.Characters, config.Lineup(team).Controllers, 0));

        // Keep the captain's formation and character choices on any team with human players.
        public static MatchConfig Opening(MatchConfig config, TeamRecord[] records)
        {
            if (!Enabled(config)) return config;
            for (int team = 0; team < 2; team++)
                if (config.IsPrime(team) && config.Humans(team) == 0)
                    config = SetTeam(config, team, CoachLineup.Pick(records[team ^ config.HostTeam], config.Team(team), team, 0, true));
            return config;
        }

        public PrimePads(MatchConfig config, TeamRecord[] records, ReadOnlySpan<byte> ram)
        {
            _penalties = new PrimePenalties(config.ViewRule);
            // Recover the actual on-field sheets, including captain edits and server recovery.
            var lineups = new TeamLineup[2];
            for (int side = 0; side < 2; side++)
            {
                int team = side ^ config.HostTeam;
                var sheet = config.Lineup(team);
                var characters = new byte[TeamLineup.Positions];
                for (int p = 0; p < characters.Length; p++)
                    characters[p] = (byte)(ram[0x532 + side + 2 * p] % TeamLineup.Positions);
                lineups[side] = new TeamLineup((Formation)ram[0x530 + side], characters, sheet.Controllers, sheet.Captain);
                if (config.IsPrime(team))
                    _coaches[side] = new CoachTeam(side, records[side], config.Team(team), lineups[side], CoachPlan.Trained, config.ViewRule);
            }
            for (int side = 0; side < 2; side++)
                _coaches[side]?.Scout(records[side ^ 1], config.Team(side ^ 1 ^ config.HostTeam), lineups[side ^ 1]);
        }

        public MatchConfig Break(MatchConfig config, ReadOnlySpan<byte> ram)
        {
            for (int team = 0; team < 2; team++)
                if (config.Humans(team) == 0 && _coaches[team ^ config.HostTeam] is { } coach)
                    config = SetTeam(config, team, coach.Break(ram));
            return config;
        }

        public void Play(MatchRules rules, ReadOnlySpan<byte> ram, HumanControl humans, Span<byte> inputs, bool paused)
        {
            _bots.Clear();
            using (PrimeControls.ForStep(rules, ram, humans))
                for (int h = 1; h <= HumanControl.Humans; h++)
                    if (humans.IsPrimePad(h))
                    {
                        _bots.SetObject(h, humans.Object(h));
                        inputs[h - 1] = 0;
                    }
            if (paused || !_bots.Active) return;
            bool series = (ram[0x57] & 0x20) != 0;
            if (!series || ram[0x59] > 2)
                foreach (var coach in _coaches) coach?.Play(ram, _bots, inputs);
            _penalties.Play(ram, humans, _bots, inputs, series);
        }
    }
}
