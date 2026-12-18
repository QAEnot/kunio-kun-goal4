using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E13.e: the shootout of a match with <see cref="MatchRules"/>, in place of the original's series (00:BBE7, <see cref="ClassicKickoffSetup"/>).
    /// The original's engine stays: <c>$05CC</c> is the kicking object (its bit 0 the kicking team), the kick ends as in the original (a goal, the
    /// keeper's catch <c>$5C</c> = $40, the ball leaving the field, the clock), the next kick comes through 07:C91A. What the rules change:
    /// <list type="bullet">
    /// <item>12 kicks (6 a team, teams alternate after every kick), then one more pair until the score differs; no early end
    /// (T358: research/notes/T358-PENALTIES.md). PK training never ends.</item>
    /// <item>The kicker (developer, 2026-12-01, revised 2026-12-08, E13.i): a team with humans kicks with its humans only, in the order of
    /// their numbers, in a circle (one human takes every kick of the team); bots never kick for it. A team without humans: the bots in
    /// T358's order, slots 0-5, the sixth the goalkeeper. Humans are the pads' objects, so a human goalkeeper kicks in turn.</item>
    /// <item>The defending goalkeeper (E13.i, as T358: the defending human keeps goal): the human of that position; else, when the team has
    /// humans, one of them takes the goalkeeper for the kick (the lowest pad's; with <see cref="HumanControl"/> the side's captain, see
    /// <see cref="KeeperHuman"/>); a team without humans: the AI. The other pads rest.</item>
    /// <item>E6.f, a match with <see cref="HumanControl"/>: the same order with humans by number; the kicker's and keeper's humans get the
    /// slots, the other humans rest (<see cref="HumanWindow"/>, a shootout).</item>
    /// <item>10 s a kick (T358: 8 s, the original's); training: T358's clock bytes, 9:59 after the first tick.</item>
    /// <item>A goalkeeper who kicks stands on the spot: X = $02E8 (T358 6E20, called from 00:BD40).</item>
    /// </list>
    /// The kick number lives in <see cref="ClassicStepState.Kick"/> (snapshots, hash) because <c>$05CC</c> holds the object.
    /// </summary>
    public static class Penalties
    {
        /// <summary>E25.i (developer 2026-12-15): after 03:B0AE, a goalkeeper who kicks (`$05CC` &amp; $0F = $0A/$0B) in a shootout is a keeper
        /// outside his zone (`$067C+X` = $80): field contexts and field contact, so he shoots instead of catching the ball.</summary>
        internal static void KickingKeeper(Span<byte> ram)
        {
            if ((ram[0x57] & 0x20) == 0) return;
            int kicker = ram[0x5CC] & 0x0F;
            if (kicker == 0x0A || kicker == 0x0B) ram[0x67C + kicker] = 0x80;
        }

        /// <summary>Kicks before the first comparison of the scores (T358: compared at <c>$05CC</c> = $0C).</summary>
        public const int Kicks = 12;

        /// <summary>Clock of a kick, seconds.</summary>
        public const int KickSeconds = 10;

        /// <summary>The kick numbers past <see cref="Kicks"/> repeat with this period: a multiple of twice every kicker cycle (6 bots,
        /// 1-6 humans), so the order does not notice.</summary>
        public const int Cycle = 120;

        /// <summary>The largest kick number.</summary>
        public const byte LastKick = Kicks + Cycle - 1;

        /// <summary>The object kicking the <paramref name="teamKick"/>-th kick (from 0) of <paramref name="team"/> (0 = even objects), with the
        /// team's humans as objects in the order of their numbers.</summary>
        public static int Kicker(int team, int teamKick, ReadOnlySpan<int> humans)
        {
            if ((uint)team > 1) throw new ArgumentOutOfRangeException(nameof(team));
            if (teamKick < 0) throw new ArgumentOutOfRangeException(nameof(teamKick));
            if (humans.Length > TeamLineup.Positions) throw new ArgumentException("A team has six positions.", nameof(humans));
            foreach (int h in humans)
                if (h < 0 || h >= 0x0C || (h & 1) != team) throw new ArgumentException($"Object {h} is not of team {team}.", nameof(humans));

            if (humans.Length > 0) return humans[teamKick % humans.Length];
            return team + 2 * (teamKick % TeamLineup.Positions);               // the bots in slot order
        }

        /// <summary>The kick after <paramref name="kick"/>.</summary>
        public static byte Next(byte kick)
        {
            if (kick > LastKick) throw new ArgumentOutOfRangeException(nameof(kick));
            return kick == LastKick ? (byte)(Kicks) : (byte)(kick + 1);
        }

        /// <summary>00:BBE7 with rules: the decision after a pair, or the kicker, keeper, pads and clock of kick <see cref="ClassicStepState.Kick"/>.
        /// Pads $0568.. hold the objects of the match's positions (00:BDB9) on entry.</summary>
        internal static void Setup(Span<byte> ram, MatchRules rules, ClassicStepState state)
        {
            int kick = state.Kick;
            if (!rules.EndlessShootout && kick >= Kicks && (kick & 1) == 0)
            {
                ram[0x52A] = ram[0x52B] = 0;
                if (ram[0x52F] != ram[0x52E])
                {
                    ram[0x52A + (ram[0x52F] > ram[0x52E] ? 1 : 0)] = 1;          // as BBF5..BC19
                    ram[0x59] = 9;
                    ram[0x57] &= 0xDF;
                    ram[0x5CC] = 0;
                    state.Kick = 0;
                    return;
                }
            }

            int team = kick & 1;
            int keeper = (team ^ 1) | 0x0A;
            int kicker;
            if (state.Humans is { } control) kicker = Extended(ram, control, team, kick >> 1, keeper);
            else
            {
                Span<int> humans = stackalloc int[ClassicPadPoll.PadCount];
                int count = 0;
                for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++)
                {
                    int obj = ram[0x568 + pad];
                    if (obj < 0x0C && (obj & 1) == team) humans[count++] = obj;
                }

                kicker = Kicker(team, kick >> 1, humans.Slice(0, count));

                // The defending keeper: the pad of that position, else the defending team's lowest pad (E13.i).
                int keeperPad = -1;
                for (int pad = 0; pad < ClassicPadPoll.PadCount && keeperPad < 0; pad++)
                    if (ram[0x568 + pad] == keeper) keeperPad = pad;
                for (int pad = 0; pad < ClassicPadPoll.PadCount && keeperPad < 0; pad++)
                {
                    int obj = ram[0x568 + pad];
                    if (obj < 0x0C && (obj & 1) != team) keeperPad = pad;
                }

                for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++)
                {
                    if (pad == keeperPad) ram[0x568 + pad] = (byte)keeper;
                    else if (ram[0x568 + pad] != kicker) ram[0x568 + pad] = 0xFF;
                }
            }

            ram[0x5CC] = (byte)kicker;
            state.Facts?.Add(new MatchFact(MatchAction.ShootoutKick, kicker, kick, other: keeper));

            for (int x = 0; x < 0x0C; x++)
            {
                bool human = false;
                for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++) human |= ram[0x568 + pad] == x;
                ram[0x650 + x] = (byte)(ram[0x650 + x] & 0x7F | (human ? 0 : 0x80));
            }

            ram[0x68E] = 0;                                                     // BC79.. as the original
            ram[0x68F] = NesRandom.Next(ram);
            ram[0x2E] = 0xFA;
            ram[0x2F] = 0xBD;
            ram[0x559] = 0;
            if (rules.EndlessShootout)
            {
                // T358 (PK training): digits 0, $FF, 0, 0; the first tick borrows through every digit to 9:59.
                ram[0x5BE] = ram[0x5C0] = ram[0x5C1] = 0;
                ram[0x5BF] = 0xFF;
            }
            else MatchStarter.SetClock(ram, KickSeconds);
        }

        /// <summary>E6.f: the kicker of a match with <see cref="HumanControl"/>: the team's humans are the objects of its humans in the order
        /// of their numbers; the slots hold the kicker's object (slot <paramref name="team"/>) and the keeper's (slot team ^ 1) when a human
        /// drives them (the keeper's: <see cref="KeeperHuman"/>), every other slot `$FF`. <see cref="HumanWindow"/> lends a slot's record to the human of its object for the kick,
        /// so every other human rests (their objects are the AI's).</summary>
        private static int Extended(Span<byte> ram, HumanControl control, int team, int teamKick, int keeper)
        {
            Span<int> humans = stackalloc int[TeamLineup.Positions];
            int count = 0;
            for (int h = 1; h <= HumanControl.Humans; h++)
            {
                byte obj = control.Object(h);
                if (obj != HumanControl.None && (obj & 1) == team) humans[count++] = obj;
            }

            int kicker = Kicker(team, teamKick, humans.Slice(0, count));
            ram.Slice(0x568, ClassicPadPoll.PadCount).Fill(HumanControl.None);
            if (control.HumanOf(kicker) != 0) ram[0x568 + team] = (byte)kicker;
            if (KeeperHuman(control, team ^ 1) != 0) ram[0x568 + (team ^ 1)] = (byte)keeper;
            return kicker;
        }

        /// <summary>E13.i: the human who keeps goal for <paramref name="side"/> in a shootout: the human of its goalkeeper; else the side's
        /// captain (<see cref="HumanWindow"/>: with none, the side's lowest-numbered human); 0 when the side has no human (the AI keeps).</summary>
        public static int KeeperHuman(HumanControl control, int side)
        {
            if (control is null) throw new ArgumentNullException(nameof(control));
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            int h = control.HumanOf(side | 0x0A);
            return h != 0 ? h : HumanWindow.Captain(control, side);
        }

        /// <summary>T358 6E20 (00:BD40): the kicking team's goalkeeper object stands on the spot.</summary>
        internal static void Spot(Span<byte> ram)
        {
            int x = (ram[0x5CC] & 0x01) | 0x0A;
            ram[0x314 + x] = 0xE8;
            ram[0x327 + x] = 0x02;
        }
    }
}
