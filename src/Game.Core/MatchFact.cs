using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core
{
    /// <summary>Optional post-match data for the host. Never part of a simulation snapshot.</summary>
    public interface IMatchResultSource
    {
        byte[] ExportResult();
    }

    /// <summary>Aggregate a participant across positions and substitutions.</summary>
    public interface IMatchPlayerTotals
    {
        (int Goals, int Shots, int Assists) Totals(int human);
    }

    /// <summary>Optional post-step consumer on the authoritative host. No callbacks run during simulation.</summary>
    public interface IMatchObserver
    {
        void Record(ReadOnlySpan<byte> ram, HumanControl? humans, IReadOnlyList<MatchFact> facts);
        void End(bool finished);
    }

    public enum MatchAction { Pass, PassShot, Shot, Contact, Goal, ThrowIn, GoalKick, Corner, FreeKickFoul, PenaltyFoul, Frame, ShootoutKick }

    /// <summary>Decisions that may already have been overwritten when the host reads the step's RAM.
    /// Detail is the shot id, contact movement, scoring side or foul variant respectively.</summary>
    public readonly struct MatchFact
    {
        public MatchFact(MatchAction action, int player, int detail = 0, bool threatensGoal = false, int other = -1)
        {
            Action = action;
            Player = player;
            Detail = detail;
            ThreatensGoal = threatensGoal;
            Other = other;
        }

        public MatchAction Action { get; }
        public int Player { get; }
        public int Detail { get; }
        public bool ThreatensGoal { get; }
        public int Other { get; }

        // 06:9DFC determines whether a foul was called. Its restart variant is a Y band.
        // Classify the victim's position at impact using the keeper's actual penalty area.
        internal static void Foul(ReadOnlySpan<byte> ram, int offender, int victim, int variant)
        {
            if (!(ClassicStepState.Current?.Facts is { } facts)) return;
            Span<byte> copy = stackalloc byte[ClassicMatch.StateSize];
            ram.CopyTo(copy); // FieldBand writes $1C/$1D, which still contain the colliding players.
            bool inside = ClassicAiTeam.FieldBand(copy, victim) == (offender & 1);
            facts.Add(new MatchFact(inside ? MatchAction.PenaltyFoul : MatchAction.FreeKickFoul, offender, variant, other: victim));
        }

        internal static void Contact(ReadOnlySpan<byte> ram, int player, int movement)
        {
            // AEAA has already set the catch flag (and ended a shootout kick) before AD8B.
            if (ClassicStepState.Current?.Facts is { } facts && (ram[0x5C] == 0 || movement == 0x0F))
            {
                int incoming = ram[0x465] & 0x7F;
                bool free = incoming == 1 || (incoming >= 4 && incoming <= 8);
                facts.Add(new MatchFact(MatchAction.Contact, player, movement, free && Threat(ram, player & 1)));
            }
        }

        // Estimate only. Continue the incoming trajectory without further players, steering or bounces.
        // 06:BB89..BB96 goal mouth, BotKeepers.Rolling horizon. Integrate mutates wind, so work on a copy.
        private static bool Threat(ReadOnlySpan<byte> ram, int side)
        {
            int vx = (short)(ram[0x3F4] | ram[0x402] << 8);
            if (side == 0 ? vx >= 0 : vx <= 0) return false;
            Span<byte> copy = stackalloc byte[ClassicMatch.StateSize];
            ram.CopyTo(copy);
            for (int step = 0; step <= 64; step++)
            {
                int x = copy[0x320] | copy[0x333] << 8;
                if (side == 0 ? x <= 0x70 : x > 0x390)
                {
                    int y = copy[0x359] | copy[0x36C] << 8;
                    int z = copy[0x392] | copy[0x3A5] << 8;
                    return y > 0xA4 && y <= 0xE4 && z <= 0x2F;
                }
                ClassicMotionIntegrator.Integrate(copy, 12);
                if (copy[0x3A5] >= 0x80)
                {
                    copy[0x392] = copy[0x3A5] = copy[0x42C] = copy[0x43A] = 0;
                }
            }
            return false;
        }
    }
}
