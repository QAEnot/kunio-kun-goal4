using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>E42.ac. One fresh Select per restart. The snapshot stores object + 1,
    /// Waiting before a call and zero outside a restart. No client-local window or clock.</summary>
    internal static class RestartCalls
    {
        internal const byte Waiting = 13;
        private const byte Select = 0x20, Beep = 0x32; // menu cursor cue

        internal static void Poll(Span<byte> ram, ClassicPrgRom rom)
        {
            var state = ClassicStepState.Current;
            if (state == null || (state.Rules == null && !state.PlayableCareer) ||
                state.Pause != 0 || (ram[0x57] & 0x20) != 0 || ram[0x55B] == ClassicKickoffSetup.PenaltyRestart) return;
            var passes = state.Passes;
            if (passes.RestartCall != 0 && passes.RestartCall != Waiting) return;
            passes.RestartCall = Waiting;
            // The previous owner can still be in $04D6 on the first frame of the formation.
            int taker = ram[0x59] == 1 ? ram[0x52A] & 1 : ram[0x4D6];
            var humans = state.Humans;
            int count = humans == null ? ClassicPadPoll.PadCount : HumanControl.Humans;
            for (int i = 0; i < count; i++)
            {
                int press = humans == null ? ram[0x08 + i] : humans.Record(i + 1)[1];
                if ((press & Select) == 0) continue;
                int obj = humans == null ? ram[0x568 + i] : humans.Object(i + 1);
                // The caller can still run into view before the kick. Only the release
                // determines visibility, and a later call never replaces the first.
                if (!Teammate(taker, obj) || ram[0x650 + obj] >= 0x80) continue;
                passes.RestartCall = (byte)(obj + 1);
                ClassicSoundEffects.Request(ram, Beep, rom);
                return;
            }
        }

        // C7D0 ends *before* a corner or goal kick launches. Movement $08 then
        // queues ball $04, whose next handler computes the actual direction.
        internal static void AfterStep(Span<byte> ram, ClassicStepState state)
        {
            if (ram[0x59] == 6 && ram[0x5A] != 6) state.Passes.RestartCall = 0;
            if (ram[0x59] == 1 || ram[0x59] == 6 || state.FieldPaused(ram)) return;
            int owner = ram[0x4D6];
            if (ram[0x59] == 2 && owner <= HumanControl.LastObject)
            {
                int action = ram[0x459 + owner] & 0x7F;
                if (ram[0x465] == 4 || action == 8 || action == 0x0A) return;
                // A free kick returns to play on pickup. Queue the normal pass on
                // that touch only, never on a later possession or a timed-out restart.
                if (ram[0x5A] == 1 && (ram[0x492] & 0x40) != 0 &&
                    Teammate(owner, state.Passes.RestartCall - 1))
                {
                    ram[0x479 + owner] = 0x0A;
                    return;
                }
            }
            state.Passes.RestartCall = 0;
        }

        // Keep a valid ordinary pass when nobody called or the caller has left the view.
        // If a scripted target is invalid, use a visible teammate or an untargeted kick.
        internal static int Target(ReadOnlySpan<byte> ram, ClassicStepState state, int owner, int ordinary)
        {
            int called = state.Passes.RestartCall - 1;
            if (Eligible(ram, state.ViewRule, owner, called)) return called;
            if (Eligible(ram, state.ViewRule, owner, ordinary)) return ordinary;
            for (int obj = owner & 1; obj <= HumanControl.LastObject; obj += 2)
                if (Eligible(ram, state.ViewRule, owner, obj)) return obj;
            return 0xFF;
        }

        private static bool Teammate(int owner, int obj) =>
            (uint)obj <= HumanControl.LastObject && obj != owner && ((owner ^ obj) & 1) == 0;

        // $D9 is last step's sprite list. Recheck the live position because the players
        // have moved before the ball handler. Exclude the area covered by the HUD.
        private static bool Eligible(ReadOnlySpan<byte> ram, ClassicViewRule rule, int owner, int obj)
        {
            if (!Teammate(owner, obj) || ram[0xD9 + obj] == 0 || (ram[0x74 + obj] & 0x7F) == 0x7F) return false;
            int cx = ram[0xF0] | ram[0xF1] << 8, cy = ram[0xF2] | ram[0xF3] << 8;
            int x = ram[0x314 + obj] | ram[0x327 + obj] << 8;
            int y = (ram[0x34D + obj] | ram[0x360 + obj] << 8) + ram[0xF5] -
                (short)(ram[0x386 + obj] | ram[0x399 + obj] << 8);
            // Fill crops its 640x256 area to the client window. The minimum
            // 416x184 field (ModernView.Layout) is visible on every peer.
            return (uint)(y - cy) < WideView.FieldLines && (rule == ClassicViewRule.Classic
                ? x - cx >= 8 && x - cx < 256 : WideView.Contains(cx, x));
        }
    }
}
