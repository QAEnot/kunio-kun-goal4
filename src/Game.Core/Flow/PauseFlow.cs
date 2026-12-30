using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// The pause of a match with rules (E13.f, developer and T358): any of the pads pauses during play; only the pad that paused resumes; a
    /// countdown of <see cref="CountdownSteps"/> steps (4-3-2-1) follows, and then play goes on. The state is one byte of
    /// <see cref="ClassicStepState.Pause"/>: 0 not paused; 1-4 paused by that pad; 5 paused, any pad may resume; 5 + n: n steps of countdown left.
    /// $5C bit 7 stays set through the countdown, as in the original's pause (07:C615).
    /// </summary>
    public static class PauseFlow
    {
        /// <summary>T358's counter $7BD3: 64 logic steps, 16 a digit.</summary>
        public const int CountdownSteps = 64;

        internal const byte Released = 5, Last = Released + CountdownSteps;
        private const byte Start = 0x10;

        /// <summary>The pad (0-3) that paused and has not resumed yet, or -1.</summary>
        public static int Owner(byte pause) => pause >= 1 && pause <= 4 ? pause - 1 : -1;

        /// <summary>The digit shown after resuming, 4 to 1; 0 when there is no countdown.</summary>
        public static int Digit(byte pause) => pause > Released ? (pause - Released - 1) / 16 + 1 : 0;

        /// <summary>The Start part of 07:C615 for a match with rules, on the presses $08-$0B. Returns the sound change: 1 the pause began,
        /// 2 play resumes, 0 none.</summary>
        internal static int Step(Span<byte> ram, ClassicStepState state) => Step(ram, state, true);

        /// <summary>E25.e: <paramref name="flag"/> false (the set piece, sub-screen 6, not in the ROM): <c>$5C</c> is left alone, the caller
        /// skips the step while <see cref="ClassicStepState.Pause"/> is not 0.</summary>
        internal static int Step(Span<byte> ram, ClassicStepState state, bool flag)
        {
            byte p = state.Pause;
            if (p == 0)
            {
                for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++)
                {
                    if ((ClassicPadWindow.Pressed(ram, pad) & Start) == 0) continue;
                    state.Pause = (byte)(pad + 1);
                    if (flag) new ClassicFieldEditor(ram).SetPauseFlag(true);
                    return 1;
                }

                return 0;
            }

            if (p > Released)
            {
                p--;
                state.Pause = p == Released ? (byte)0 : p;
                if (state.Pause != 0) return 0;
                if (flag) new ClassicFieldEditor(ram).SetPauseFlag(false);
                return 2;
            }

            bool resume = false;
            for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++)
                if ((ClassicPadWindow.Pressed(ram, pad) & Start) != 0 && (p == Released || p == pad + 1)) resume = true;
            if (resume) state.Pause = Last;
            return 0;
        }
    }
}
