using System;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Messages
{
    /// <summary>Restart choices for a successor host. The original Start remains the input to the
    /// simulation hash. Admissions and captain succession update this roster, halftime edits do not.</summary>
    internal sealed class MatchOpening
    {
        public MatchOpening(MatchConfig config, byte tune = 0, string track = "")
        {
            Config = config;
            Tune = tune;
            Track = track;
        }

        public MatchConfig Config { get; }
        public byte Tune { get; }
        public string Track { get; }
        public MatchOpening WithRoster(MatchConfig config) => new MatchOpening(config, Tune, Track);

        internal void Write(ref SpanWriter w, ReadOnlySpan<byte> live)
        {
            // Before the first lineup edit the existing config already describes the opening.
            byte[] bytes = Config.ToBytes();
            bool separate = !live.SequenceEqual(bytes);
            w.U8((byte)(separate ? 1 : 0));
            if (separate) w.Bytes(bytes);
            w.U8(Tune);
            w.String(Track);
        }

        internal static MatchOpening Read(ref SpanReader r, MatchConfig live)
        {
            int separate = r.U8();
            if (separate > 1) throw new FormatException("Invalid restart flag.");
            var config = separate == 0 ? live : MatchConfig.Read(r.Bytes(MatchConfig.Size));
            if (config.Mode != MatchMode.Minibattle || config.Mode != live.Mode || config.HostTeam != live.HostTeam ||
                config.Team(0) != live.Team(0) || config.Team(1) != live.Team(1) ||
                config.Humans(0) != live.Humans(0) || config.Humans(1) != live.Humans(1))
                throw new FormatException("Incompatible restart roster.");
            byte tune = r.U8();
            string track = r.String();
            if (tune > MatchCommands.MaxTune || track.Length != 0 && (tune != 4 || !LobbyState.ValidTrack(track)))
                throw new FormatException("Invalid restart music.");
            return new MatchOpening(config, tune, track);
        }
    }
}
