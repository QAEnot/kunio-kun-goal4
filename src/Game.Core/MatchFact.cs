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
        internal static bool Foul(ReadOnlySpan<byte> ram, int offender, int victim, int variant)
        {
            Span<byte> copy = stackalloc byte[ClassicMatch.StateSize];
            ram.CopyTo(copy); // FieldBand writes $1C/$1D, which still contain the colliding players.
            bool inside = ClassicAiTeam.FieldBand(copy, victim) == (offender & 1);
            ClassicStepState.Current?.Facts?.Add(new MatchFact(inside ? MatchAction.PenaltyFoul : MatchAction.FreeKickFoul, offender, variant, other: victim));
            return inside;
        }

        internal static void Contact(ReadOnlySpan<byte> ram, int player, int movement)
        {
            var cpu = ClassicImage.From(ram);
            // AEAA has already set the catch flag (and ended a shootout kick) before AD8B.
            var state = ClassicStepState.Current;
            if (state == null || (cpu.MatchFlags != 0 && movement != 0x0F)) return;
            int incoming = cpu.Ball.Movement & 0x7F;
            bool free = incoming == 1 || (incoming >= 4 && incoming <= 8);
            state.Facts?.Add(new MatchFact(MatchAction.Contact, player, movement, free && Threat(ram, player & 1)));
        }

        // Estimate only. Continue the incoming trajectory without further players, steering or bounces.
        // 06:BB89..BB96 goal mouth, BotKeepers.Rolling horizon. Integrate mutates wind, so work on a copy.
        private static bool Threat(ReadOnlySpan<byte> ram, int side)
        {
            var cpu = ClassicImage.From(ram);
            int vx = (short)(cpu.Ball.VelocityX);
            if (side == 0 ? vx >= 0 : vx <= 0) return false;
            Span<byte> copy = stackalloc byte[ClassicMatch.StateSize];
            var ballImage = ClassicImage.From(copy);
            ram.CopyTo(copy);
            for (int step = 0; step <= 64; step++)
            {
                int x = ballImage.Ball.X;
                if (side == 0 ? x <= 0x70 : x > 0x390)
                {
                    int y = ballImage.Ball.Y;
                    int z = ballImage.Ball.Z;
                    return y > 0xA4 && y <= 0xE4 && z <= 0x2F;
                }
                ClassicMotionIntegrator.Integrate(copy, 12);
                if (ballImage.Ball.ZHigh >= 0x80)
                {
                    ballImage.Ball.ZLow = ballImage.Ball.ZHigh = ballImage.Ball.VelocityZLow = ballImage.Ball.VelocityZHigh = 0;
                }
            }
            return false;
        }
    }
}
