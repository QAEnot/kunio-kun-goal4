using System;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Simulation
{
    /// <summary>
    /// The match as the netcode sees it (E5.f): steps by 12 input bytes (one per human number, NETPLAY.md §1), commands applied before a
    /// step (§8), the state hash and snapshot (§7.3). <see cref="ClassicNetMatch"/> is the real one (a <c>ClassicMatch</c> and the mode
    /// adapter of §7.1); tests use small fakes so the server and client logic runs without the ROM.
    /// </summary>
    public interface INetMatch
    {
        /// <summary>NES frames of the next step: <c>max($05E6, 1)</c> read from the state after the last step (NETPLAY.md §6).</summary>
        int Frames { get; }

        /// <summary>The match is over (further steps change nothing).</summary>
        bool Over { get; }

        /// <summary>The config team (0/1) that won, -1 for a draw; meaningful once <see cref="Over"/>.</summary>
        int Winner { get; }

        /// <summary>A held half break (<c>MatchRules.HoldsBreaks</c>) waits for <see cref="CommandId.EndBreak"/>: the server stops
        /// issuing steps (NETPLAY.md §6 "Held break").</summary>
        bool HeldBreak { get; }

        /// <summary>A pause or a held break: the captains' controller changes are allowed.</summary>
        bool Changeable { get; }

        /// <summary>Empty when <paramref name="command"/> can be applied now, else why not. The server checks before it schedules a
        /// command, so every peer can apply it.</summary>
        string Check(Command command);

        /// <summary>Applies a command before the next step (§8). Throws when <see cref="Check"/> would refuse it.</summary>
        void Apply(Command command);

        /// <summary>One step with the 12 input bytes by human number (index 0 = human 1).</summary>
        void Step(ReadOnlySpan<byte> inputs);

        ulong Hash();

        byte[] SaveState();

        /// <summary>Simulates a step without commands and returns its pre-step snapshot for rollback.
        /// A client may share the same immutable snapshot with its picture until both are done with it.</summary>
        ReadOnlyMemory<byte> SaveAndStep(ReadOnlySpan<byte> inputs)
        {
            byte[] before = SaveState();
            Step(inputs);
            return before;
        }

        /// <summary>Restores a <see cref="SaveState"/> snapshot (the client's rollback, E5.g; a resync, E5.j).</summary>
        void LoadState(ReadOnlySpan<byte> state);

        /// <summary>The engine object (side + 2 × position) human <paramref name="human"/> (1-12) drives; −1 for none or when the
        /// match has no controller commands (a classic line-up: the four pads; E5.p then gives the human neutral input instead).</summary>
        int PositionOf(int human) => -1;

        /// <summary>The human (1-12) driving engine object <paramref name="obj"/>, 0 for the AI; −1 without controller commands.</summary>
        int HumanAt(int obj) => -1;

        /// <summary>The half, clock and score for the admin panel (E29.b); null when the match has none.</summary>
        MatchClock? Clock => null;
    }

    /// <summary>What the match shows: the half (1-4: 3 and 4 are overtime), the half's clock in seconds (time left) and the score by
    /// config team (0/1, as the room's teams).</summary>
    public readonly struct MatchClock
    {
        public MatchClock(int half, int seconds, int score0, int score1)
        {
            Half = half;
            Seconds = seconds;
            Score0 = score0;
            Score1 = score1;
        }

        public int Half { get; }
        public int Seconds { get; }
        public int Score0 { get; }
        public int Score1 { get; }
    }
}
