using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E6.g: controller changes during a match with <see cref="HumanControl"/> (research/notes/TWELVE_PLAYERS.md §3.5), applied by
    /// <see cref="ClassicMatch.SetController"/> and <see cref="ClassicMatch.SwapControllers"/> before a step. Like a pad input, all peers
    /// apply a command before the same step (the server sends them, E5); the result is the snapshot's (<see cref="HumanControl"/> and the
    /// RAM), so the hash covers it.
    /// <list type="bullet">
    /// <item>A position to the AI (disconnect, SELECT held in pause): any time.</item>
    /// <item>A position to a human, and swapping two positions' controllers (the captain's changes): in a pause or a half break only. A
    /// human who drove another object leaves it to the AI.</item>
    /// <item>The RAM follows: `$0650` bit 7 of the objects (a running set piece keeps its taker and the keepers the AI's: E6.e and
    /// 01:BE88; the keepers' saved bit `$068C/$068D` follows the controller), the resident slots (<see cref="HumanSetup"/>, or in a
    /// shootout the kick's slots as <see cref="Penalties"/> sets them); the window's records stay with their humans.</item>
    /// <item>A captain who leaves their side is replaced by the side's lowest-numbered human (0: none).</item>
    /// </list>
    /// </summary>
    public static class HumanCommands
    {
        /// <summary>The engine object of <paramref name="position"/> (0-5) on <paramref name="side"/> (0/1).</summary>
        public static byte Object(int side, int position)
        {
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            if ((uint)position >= TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(position));
            return (byte)(side + 2 * position);
        }

        /// <summary>A pause (<see cref="PauseFlow"/>) or a half break: the controllers may change.</summary>
        public static bool Changeable(ClassicStepState state) =>
            (state ?? throw new ArgumentNullException(nameof(state))).Pause != 0 || state.HalfBreak;

        /// <summary>Position <paramref name="position"/> of <paramref name="side"/> to <paramref name="human"/> (1-12), or to the AI (0).</summary>
        internal static void SetController(Span<byte> ram, ClassicStepState state, int side, int position, int human)
        {
            ClassicRam.Validate(ram);
            HumanControl humans = Humans(state);
            byte obj = Object(side, position);
            if (human < 0 || human > HumanControl.Humans) throw new ArgumentOutOfRangeException(nameof(human));
            if (human != 0 && !Changeable(state)) throw new InvalidOperationException("A human takes a position only in a pause or a half break.");

            Reseat(ram, humans, state.Rules, () =>
            {
                int driver = humans.HumanOf(obj);
                if (driver == human) return;
                if (driver != 0) Leave(humans, driver);
                if (human != 0)
                {
                    if (humans.Object(human) != HumanControl.None) Leave(humans, human);
                    else if (state.Rules?.UsesBotPads == true) humans.Record(human).Clear();
                    humans.SetObject(human, obj);
                }
            });
        }

        /// <summary>The controllers of positions <paramref name="a"/> and <paramref name="b"/> of <paramref name="side"/> change places
        /// (a pause or a half break only).</summary>
        internal static void Swap(Span<byte> ram, ClassicStepState state, int side, int a, int b)
        {
            ClassicRam.Validate(ram);
            HumanControl humans = Humans(state);
            byte objA = Object(side, a), objB = Object(side, b);
            if (!Changeable(state)) throw new InvalidOperationException("Positions change only in a pause or a half break.");
            if (a == b) return;

            Reseat(ram, humans, state.Rules, () =>
            {
                int ha = humans.HumanOf(objA), hb = humans.HumanOf(objB);
                if (ha != 0) humans.SetObject(ha, HumanControl.None);
                if (hb != 0) humans.SetObject(hb, objA);
                if (ha != 0) humans.SetObject(ha, objB);
            });
        }

        private static HumanControl Humans(ClassicStepState state) =>
            (state ?? throw new ArgumentNullException(nameof(state))).Humans
            ?? throw new InvalidOperationException("The match has no humans (E6).");

        // A human leaves their object (to the AI); their pad record starts afresh when they come back.
        private static void Leave(HumanControl humans, int human)
        {
            humans.SetObject(human, HumanControl.None);
            humans.Record(human).Clear();
        }

        // The change between the window's residents' records leaving the RAM slots and the new residents' going in, then the RAM's bytes.
        private static void Reseat(Span<byte> ram, HumanControl humans, MatchRules? rules, Action change)
        {
            using (BotControls.ForStep(rules, ram, humans)) HumanWindow.Sync(ram, humans);
            change();
            for (int side = 0; side < 2; side++)
            {
                int captain = humans.Captain(side);
                if (captain != 0 && humans.Object(captain) != HumanControl.None && (humans.Object(captain) & 1) == side) continue;
                humans.SetCaptain(side, Lowest(humans, side));
            }

            using var bots = BotControls.ForStep(rules, ram, humans);
            if (new ClassicFieldState(ram).Shootout) Kick(ram, humans);
            else Controls(ram, humans);
            HumanWindow.Put(ram, humans);
        }

        private static int Lowest(HumanControl humans, int side)
        {
            for (int h = 1; h <= HumanControl.Humans; h++)
                if (humans.Object(h) != HumanControl.None && (humans.Object(h) & 1) == side) return h;
            return 0;
        }

        // Outside a shootout: HumanSetup's bytes, with a running set piece's forced AI (its taker, 01:BE88's keepers) kept.
        private static void Controls(Span<byte> ram, HumanControl humans)
        {
            var cpu = ClassicImage.From(ram);
            bool setPiece = cpu.Subscreen == 6;
            var window = new ClassicPadWindow(ram);
            int taker = new ClassicFieldState(ram).LastOwner;
            Span<bool> forced = stackalloc bool[ClassicFieldState.PlayerCount];
            for (int x = 0; x < forced.Length; x++)
                forced[x] = setPiece && (x == taker || x >= 0x0A) && window.IsCpu(x);

            // Apply saves the regular keeper bits before any temporary overrides.
            HumanSetup.Apply(ram, humans);
            if (setPiece)
                for (int x = 0; x < forced.Length; x++)
                    if (forced[x]) window.SetCpu(x, true);
        }

        // In a shootout: the kick's slots as Penalties sets them (the kicker's and keeper's humans), the other objects the AI's.
        private static void Kick(Span<byte> ram, HumanControl humans)
        {
            var cpu = ClassicImage.From(ram);
            int kicker = cpu.ShootoutCounter & 0x0F, team = kicker & 1, keeper = (team ^ 1) | 0x0A;
            var window = new ClassicPadWindow(ram);
            window.Assignments.Fill(HumanControl.None);
            if (kicker <= HumanControl.LastObject && humans.HumanOf(kicker) != 0) window.Assignments[team] = (byte)kicker;
            if (humans.HumanOf(keeper) != 0) window.Assignments[(team ^ 1)] = (byte)keeper;
            window.ApplyAssignments();
        }
    }
}
