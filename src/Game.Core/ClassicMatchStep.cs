using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Receives every schedule-level call of a Classic logic step. <see cref="Leaf"/> is
    /// called before each leaf in original order, ported or not; <see cref="Execute"/>
    /// performs a leaf that Core does not implement yet. Far calls through 07:C344 use
    /// <see cref="ClassicMatchStep.Far"/> identifiers.
    /// </summary>
    public interface IClassicStepHost
    {
        void Leaf(ushort routine, int x, bool ported);
        void Execute(ushort routine, Span<byte> ram, int x, byte a);

        /// <summary>Raw bytes of the four pads for one poll (07:EDCD), in read order A..Right = bit 7..0.</summary>
        void ReadPads(Span<byte> pads);

        /// <summary>
        /// NMIs (frames) that elapse for this step; each runs the sound driver 00:8183 once (07:C308).
        /// The main loop waits until the NMI counter $51 reaches $05E6 and for at least one NMI, so the
        /// default is max($05E6, 1). On hardware a step that overruns its frames gets one more (lag);
        /// Core does not count CPU cycles, so lag is not modelled by default. A recorded replay can
        /// return the recorded count.
        /// </summary>
        int Frames(ReadOnlySpan<byte> ram) => ram[0x5E6] == 0 ? 1 : ram[0x5E6];
    }

    /// <summary>
    /// One iteration of the main loop 07:C478, which is one logic step (it ends when the NMI
    /// counter $51 reaches $05E6, normally three frames or more under lag). Core owns the
    /// schedule: the order of calls, the branch decisions of the main loop, the match
    /// sub-screens $59 = 1 (07:C57D, waiting for kickoff) and 2 (07:C615, play), and the
    /// object step 06:BD6A. Leaves that are not ported yet go to the host.
    /// The wait for NMI ($51/$52) is hardware timing; of the NMI work only the sound driver runs
    /// (<see cref="IClassicStepHost.Frames"/> times per step).
    /// </summary>
    public static class ClassicMatchStep
    {
        /// <summary>Identifier of a 07:C344 far call with the given table index.</summary>
        public static ushort Far(int id) => (ushort)(0xFF00 | id);

        public static void Run(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host) => Run(ram, rom, host, null);

        /// <param name="apu">Receives the APU register writes of the sound driver (optional).</param>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, ClassicApu? apu) => Run(ram, rom, host, apu, null);

        /// <param name="apu">Receives the APU register writes of the sound driver (optional).</param>
        /// <param name="sink">Told about every NMI and every direct 07:EFAD call of this step, in order (optional; see <see cref="ClassicNmi"/>).</param>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, ClassicApu? apu, IClassicFrameSink? sink)
            => Run(ram, rom, host, apu, sink, null);

        /// <param name="state">What the step leaves besides RAM (the pad 3 freeze, E4.10). With a state, a step that
        /// enters or continues the 07:CEA0 freeze is one frame of it and ends there unless pad 3's Select resumes the
        /// game; without one the freeze loops inside this call (only for hosts that give new pads on every poll).</param>
        public static void Run(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, ClassicApu? apu, IClassicFrameSink? sink, ClassicStepState? state)
        {
            ClassicRam.Validate(ram);
            // E8.g: a match with rules is over at the original's main menu (MatchRules.IsOver); a step there would run that menu (and its
            // sub-screens, whose data a pack need not hold). Nothing happens, as ClassicMatch.Step does; hosts stop at Over.
            if (state?.Rules != null && Flow.MatchRules.IsOver(ram)) return;
            using var nmi = ClassicNmi.Enter(rom, apu, host.Frames(ram) > 0, sink);
            using var scope = ClassicStepState.Enter(state);
            if (state != null)
            {
                if (Flow.MatchRules.Held(state)) throw new InvalidOperationException("The break between halves is held: end it with MatchRules.EndBreak first (E14.n).");
                state.HalfBreak = false;
                if (ram[0x59] != 2 && state.Moves.Active) state.Moves.Clear();
            }
            bool onGoalBoard = ram[0x58] == 0 && ram[0x59] == 5;
            if (state is { ReplayEnabled: true })
            {
                var replay = state.Replay;
                if (replay.Playing)
                {
                    Span<byte> inputs = stackalloc byte[ClassicPadPoll.PadCount];
                    host.ReadPads(inputs);
                    ClassicPadPoll.Poll(ram, inputs);
                    if (!SpectatorSkip(state) && replay.Continue(ram, state.Humans))
                    {
                        // Leave gameplay, weather and the random stream at the kickoff boundary.
                        int frames = host.Frames(ram);
                        for (int i = 0; i < frames; i++)
                        {
                            if ((ram[0x7E5] & 2) == 0) Sound(ram, rom, host, 0x0C); // driver End8559
                            sink?.Nmi(ram);
                            ClassicSoundDriver.Update(ram, rom, apu);
                            replay.Advance();
                        }
                        return;
                    }
                }
                replay.BeginStep(ram, state);
            }
            if (state is { Pad3Freeze: true })
            {
                if (!ClassicPadPoll.FreezeFrame(ram, host)) return;            // still frozen: this step was one frame
                state.Pad3Freeze = false;
            }
            else
            {
                ram[0x51] = 0;
                CallFar(ram, rom, host, 0x16);
                host.Leaf(0xCEA0, 0, true);
                // 07:CEA0 is a debug stop on pad 3's Select; a match with rules has players on that pad (E13.f).
                if (state == null) ClassicPadPoll.DebugFreeze(ram, host);
                else if (state.Rules == null && !state.PlayableCareer && (ram[0x0A] & 0x20) != 0 && !ClassicPadPoll.FreezeFrame(ram, host))
                {
                    state.Pad3Freeze = true;                                    // the next steps continue the loop
                    return;
                }
            }
            ram[0x5A] = ram[0x59];
            ram[0x300]++;
            CallFar(ram, rom, host, 0x01);
            host.Leaf(0xEE35, 0, true); NesRandom.Next(ram);
            host.Leaf(0xEDCD, 0, true);
            Span<byte> pads = stackalloc byte[ClassicPadPoll.PadCount];
            host.ReadPads(pads);
            ClassicPadPoll.Poll(ram, pads);
            if (state?.Humans != null) Flow.HumanWindow.Settle(ram, state.Humans);   // E6.c: the slots hold their residents' records
            IndirectTarget(ram, rom, 0xC4A3, ram[0x58]);
            switch (ram[0x58])
            {
                case 0: MatchScreen(ram, rom, host); break;
                case 1:
                    if (!ClassicStartScreens.HandlesTitle(ram)) { External(ram, host, 0xC25D); break; }
                    host.Leaf(0xC25D, 0, true);                                 // LDA #$18 / JMP C344
                    ClassicStartScreens.Title(ram, rom);
                    break;
                case 2:
                    if (!ClassicHalfTimeMenu.Handles(ram)) { External(ram, host, 0xC2DA); break; }
                    host.Leaf(0xC2DA, 0, true);                                 // LDA #$12 / JMP C344
                    ClassicCpuSpace.FarCallEffects(ram, rom, 0x12);
                    ClassicHalfTimeMenu.Step(ram, rom);
                    break;
                case 3:
                    host.Leaf(0xC26C, 0, true);                                 // LDA #$2F / JMP C344
                    ClassicCpuSpace.FarCallEffects(ram, rom, 0x2F);
                    ClassicResultsScreen.Step(ram, rom);
                    break;
                default: throw new NotSupportedException($"Screen ${ram[0x58]:X2} is outside the main-loop table.");
            }
            // E38.a: shorten the field wait set by CF93. The net clocks and offline observer read this
            // same byte. Keep all three gameplay weather updates, including tornado and lightning timers.
            int extraWeather = 0;
            if (state != null && ram[0x58] == 0 && ram[0x5E6] != 0)
            {
                int fps = state.Rules?.SimulationFps ?? state.ClassicSimulationFps;
                if (fps != 20)
                {
                    ram[0x5E6] = (byte)Flow.MatchRate.FramesPerStep(fps);
                    extraWeather = 3 - ram[0x5E6];
                }
            }
            // C4C3: wait for the NMIs of this step; every NMI runs the sound driver (07:C308 -> 00:8183).
            var capture = state != null && !state.FieldPaused(ram) && state.Replay.PrepareCapture(ram) ? state.Replay : null;
            if (capture != null) capture.Recording = true;
            ClassicNmi.StepFrames(ram, rom, apu, host.Frames(ram), capture);
            state?.Replay.EndStep(onGoalBoard && ram[0x59] == 0);
            for (int i = 0; i < extraWeather; i++) ClassicNmi.Weather(ram, rom);
        }

        /// <summary>07:C506.</summary>
        private static void MatchScreen(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            if (ram[0x58B] >= 0x80 && ClassicTitleAttract.Gate(ram, rom)) return;     // C506..C50B: JSR C4DB (demo gate)
            IndirectTarget(ram, rom, 0xC51F, ram[0x59]);
            bool setPiece = ram[0x59] == 6;
            SubScreen(ram, rom, host);
            if (ClassicStepState.Current is { } current && current.Passes.RestartCall != 0)
                Flow.RestartCalls.AfterStep(ram, current);
            // E6.e: the set piece's taker goes back to its human when sub-screen 6 ends.
            if (setPiece && ram[0x59] != 6 && ClassicStepState.Current?.Humans is { } humans) Flow.HumanSetPiece.GiveBack(ram, humans);
        }

        // A CPU-only local match has an extended line-up with no RAM pad residents.
        // HumanWindow.Poll still records edges. Never route them to a player or a network room.
        private static bool SpectatorSkip(ClassicStepState? state)
        {
            if (state?.Rules?.LocalCpuVsCpu != true || state.Humans == null) return false;
            for (int pad = 1; pad <= ClassicPadPoll.PadCount; pad++)
                if ((state.Humans.Record(pad)[1] & 0x90) != 0) return true;
            return false;
        }

        private static void SubScreen(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            switch (ram[0x59])
            {
                case 0: KickoffSetup(ram, rom, host); break;
                case 1: WaitForKickoff(ram, rom, host); break;
                case 2: Play(ram, rom, host); break;
                case 3: Celebration(ram, rom, host); break;
                case 4: ScreenChange(ram, rom, host, 0x10, 0x05, 0x0C); break;
                case 7: case 0x0B: ScreenChange(ram, rom, host, 0x10, 0x05, 0x09); break;
                case 9: ScreenChange(ram, rom, host, 0x2D, 0x05, 0x09); break;
                case 5: case 8: case 0x0C: ScoreScreen(ram, rom, host, true); break;
                case 0x0A: CallFar(ram, rom, host, 0x2E); ScoreScreen(ram, rom, host, false); break;
                case 6: SetPiece(ram, rom, host); break;
                default: throw new NotSupportedException($"Match sub-screen ${ram[0x59]:X2} is outside the 07:C51F table.");
            }
        }

        /// <summary>07:C539: kickoff setup after a goal or a half.</summary>
        private static void KickoffSetup(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            ram[0x4F] = 0xC0;
            host.Leaf(0xEF5A, 0, true); ram[0x4D] &= 0xF9;                 // EF5A: rendering off ($2001 shadow)
            FieldSetup(ram, rom, host);
            External(ram, host, 0xDE0B);
            ram[0x5B3] = 2;
            ram[0x5B2] = ram[0x5B6] = ram[0x5B5] = ram[0x5E2] = ram[0x5F0] = 0;
            ram[0x678] = ram[0x679] = ram[0x67A] = ram[0x67B] = ram[0x684] = ram[0x685] = 0xFF;
            Objects(ram, rom, host);
            host.Leaf(0xBECC, 0, true); ClassicMarkers.Run(ram, rom);
            CallFar(ram, rom, host, 0x14);
        }

        /// <summary>
        /// 07:CF93: field setup before a kickoff. RAM bookkeeping is ported; the screen drawing,
        /// CHR banks and far $03 (03:A995, team setup) are separate leaves.
        /// </summary>
        private static void FieldSetup(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            ram[0x5F0] = ram[0x5AB] = ram[0x5FD] = 0;
            ram[0x5FA] = ram[0x67C] = ram[0x67D] = ram[0x5F5] = 0xFF;
            host.Leaf(0xE7D9, 0, true); ClassicMatchFlow.FieldMap(ram, rom);
            host.Leaf(0xC326, 0, true); ClassicKickoffSetup.Run(ram, rom);
            if (ClassicStepState.Current?.Humans is { } humans) Flow.HumanWindow.ClearGestures(humans);   // E6.c: BD9F for every human
            Shadow(ram, host, 0xEE9A);
            ram[0x5AC] = ram[0x5F4];
            ram[0x5AD] = 0x0F;
            ram[0x5BC] = ram[0x5F2];                                           // $A000 = 1: mirroring (hardware)
            ram[0x5BD] = (byte)(ram[0x5F2] + 4);
            Shadow(ram, host, 0xEE7D);
            ram[0x56] = 0xB1;
            Shadow(ram, host, 0xECA9);
            Shadow(ram, host, 0xEE71);
            Shadow(ram, host, 0xECC1);
            External(ram, host, 0xE3D9);
            CallFar(ram, rom, host, 0x03);
            byte status;
            if ((ram[0x57] & 0x20) != 0) { ram[0x55A] = 0x0D; status = 0x83; }
            else if (ram[0x55B] == ClassicKickoffSetup.PenaltyRestart && ClassicStepState.Current?.Rules?.Netplay == true) status = 0x84;
            else status = ram[0x55B] != 0 ? (byte)0x85 : (byte)0x80;
            ram[0x5F8] = status;
            ram[0x5F9] = 0;
            Sound(ram, rom, host, ram[0x55A]);
            ram[0x5E6] = 3;
            Shadow(ram, host, 0xEE65);
            Shadow(ram, host, 0xECCB);
        }

        /// <summary>07:C699: play continues behind the goal/half-end cut-scene (timer $05E2).</summary>
        private static void Celebration(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            ram[0x5AB] &= 0xCF;
            External(ram, host, 0xDE0B);
            External(ram, host, 0xDE47);
            host.Leaf(0xCAEE, 0, true); ClassicCamera.Apply(ram);
            CallFar(ram, rom, host, 0x17);
            CallFar(ram, rom, host, 0x1E);
            CallFar(ram, rom, host, 0x00);
            Objects(ram, rom, host);
            CallFar(ram, rom, host, 0x15);
            CallFar(ram, rom, host, 0x1B);
            External(ram, host, 0xF3A5);
            CallFar(ram, rom, host, 0x14);
            CallFar(ram, rom, host, 0x11);
            if (ram[0x5E2] >= 0x20 && (ram[0x5C] & 0x02) != 0) ram[0x3AD] = (byte)((ram[0x4D6] & 0x0F) | 0x40);
            bool end;
            if (ram[0x5E2] < 0x40)
            {
                end = (ram[0x08] & 0x30) != 0 ||
                    ((ram[0x5C] & 0x02) != 0 && SpectatorSkip(ClassicStepState.Current));
                if (!end) ram[0x5E2]++;
            }
            else end = ram[0x5E2] != 0xFF;
            if (end)
            {
                host.Leaf(0xD047, 0, true); ClassicFade.StartOut(ram);                                   // C6F4
                Sound(ram, rom, host, 0);
                ram[0x5E2] = 0xFF;
                ram[0x466] = 0;
            }
            host.Leaf(0xD073, 0, true); ClassicFade.Step(ram, rom);                                       // C706
            if ((ram[0x5B2] & 0xC0) == 0xC0)
            {
                host.Leaf(0xC91A, 0, true); ClassicMatchFlow.NextSubScreen(ram, rom);
                ram[0x5C] = 0;
                ram[0x5E2] = 0;
            }
        }

        /// <summary>07:C71E (4), C743 (7, $0B), C75D (9): draw the next screen, then fade in (C735).</summary>
        private static void ScreenChange(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, int first, int second, byte music)
        {
            CallFar(ram, rom, host, first);
            ClassicMatchFlow.ResetCamera(ram);                                 // CA1F
            Shadow(ram, host, 0xECA9);
            Shadow(ram, host, 0xEE71);
            Shadow(ram, host, 0xECC1);
            host.Leaf(0xCA58, 0, true); ClassicMatchFlow.ScoreGap(ram);
            CallFar(ram, rom, host, second);
            Shadow(ram, host, 0xECCB);
            Shadow(ram, host, 0xEE65);
            Sound(ram, rom, host, music);
            ram[0x5E2] = 0;
            host.Leaf(0xD04F, 0, true); ClassicFade.StartIn(ram);
            ram[0x59]++;
        }

        /// <summary>07:C77D (5, 8, $0C) and its tail C786 (also $0A after far $2E).</summary>
        private static void ScoreScreen(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, bool full)
        {
            if (full)
            {
                host.Leaf(0xCAEE, 0, true); ClassicCamera.Apply(ram);
                host.Leaf(0xBE42, 0, true); ClassicScoreScreenMotion.Step(ram, rom);
                CallFar(ram, rom, host, 0x1B);
            }
            CallFar(ram, rom, host, 0x14);                                     // C786
            host.Leaf(0xD073, 0, true); ClassicFade.Step(ram, rom);
            int flag = ram[0x5B2];
            if (flag < 0x80) return;
            if ((flag & 0x40) != 0) { host.Leaf(0xC91A, 0, true); ClassicMatchFlow.NextSubScreen(ram, rom); return; }
            if (ram[0x5E2] == 0) ram[0x5E8] = ram[0x5EC];                       // C79A
            ram[0x5E2]++;
            bool skip = (ram[0x08] & 0x30) != 0 ||
                        (ram[0x59] == 5 && SpectatorSkip(ClassicStepState.Current)) ||
                        (ram[0x59] != 0x05 && (ram[0x08] & 0xC0) != 0) ||
                        ram[0x5E2] >= 0xF0;
            if (!skip) return;
            host.Leaf(0xD047, 0, true); ClassicFade.StartOut(ram);                                       // C7C2
            ram[0x5E8] = 0;
            if (ram[0x59] != 5 || ClassicStepState.Current?.Replay.KeepMusic != true)
                Sound(ram, rom, host, 0);
        }

        /// <summary>07:C7D0: set piece; returns to play (sub-screen 2) when $5C is cleared.</summary>
        private static void SetPiece(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            // E25.e (developer 2026-12-15, not in the ROM): a match with rules pauses in the set piece too; $5C is left alone.
            if (ClassicStepState.Current is { Rules: { } } state)
            {
                PauseSounds(ram, rom, host, Flow.PauseFlow.Step(ram, state, false));
                if (state.Pause != 0)
                {
                    External(ram, host, 0xDE47);
                    host.Leaf(0xCAEE, 0, true); ClassicCamera.Apply(ram);
                    return;
                }
            }
            Flow.RestartCalls.Poll(ram, rom);
            External(ram, host, 0xDE0B);
            External(ram, host, 0xDE47);
            host.Leaf(0xCAEE, 0, true); ClassicCamera.Apply(ram);
            CallFar(ram, rom, host, 0x17);
            CallFar(ram, rom, host, 0x1E);
            CallFar(ram, rom, host, 0x00);
            host.Leaf(0xD6E7, 0, true); ClassicMatchClock.Tick(ram, rom);
            Objects(ram, rom, host);
            if (ClassicStepState.Current is { Rules: { } }) Flow.CornerGuard.Apply(ram);  // E25.j: not in the ROM
            CallFar(ram, rom, host, 0x15);
            SetPieceCamera(ram, rom);
            CallFar(ram, rom, host, 0x1B);
            host.Leaf(0xBECC, 0, true); ClassicMarkers.Run(ram, rom);
            CallFar(ram, rom, host, 0x14);
            if (ram[0x5C] != 0) return;
            ram[0x59] = 2;
            ram[0x3AD] &= 0x7F;
        }

        /// <summary>07:C80B: the ball stops while invisible; the camera copy is nudged by 8 toward the field.</summary>
        private static void SetPieceCamera(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[0xE5] == 0) ram[0x402] = ram[0x3F4] = ram[0x41E] = ram[0x410] = 0;
            if ((ram[0x5C] & 0x04) != 0) { ram[0x3AD] &= 0x7F; return; }
            int camera = ram[0xF0] | ram[0xF1] << 8;
            int low = Fixed(rom, 0xC873) | Fixed(rom, 0xC874) << 8, high = Fixed(rom, 0xC875) | Fixed(rom, 0xC876) << 8;
            int y;
            if (camera < low) y = 0;
            else if (camera >= high) y = 2;
            else return;
            camera = (camera + (Fixed(rom, 0xC877 + y) | Fixed(rom, 0xC878 + y) << 8)) & 0xFFFF;
            ram[0xF0] = (byte)camera;
            ram[0xF1] = (byte)(camera >> 8);
        }

        private static byte Fixed(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));

        /// <summary>07:C57D.</summary>
        private static void WaitForKickoff(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            Flow.RestartCalls.Poll(ram, rom);
            CallFar(ram, rom, host, 0x00);
            Objects(ram, rom, host);
            host.Leaf(0xBECC, 0, true); ClassicMarkers.Run(ram, rom);
            External(ram, host, 0xF3A5);
            CallFar(ram, rom, host, 0x14);
            host.Leaf(0xD073, 0, true); ClassicFade.Step(ram, rom);
            if (ram[0x5B2] < 0x80) return;
            if (ram[0x5FA] >= 0x80 && ram[0x5F8] != 2 && ram[0x5F8] != 3 && ram[0x5F8] != 6)
                ram[0x5FA] = ram[0x5F7] = 0;
            CallFar(ram, rom, host, 0x17);
            if ((ram[0x5C] & 0x20) != 0)
            {
                host.Leaf(0xC87B, 0, true); KickoffDelay(ram);               // C5B9 JSR C87B
                if ((ram[0x5C] & 0x20) != 0) return;
            }
            else if ((ram[0x492] & 0x40) != 0) return;
            ram[0x59]++;
            ram[0x5C] = 0;
            ram[0x52A] = ram[0x52B] = 0;
            host.Leaf(0xD01F, 0, true); ClassicMatchClock.TeamBackground(ram);
            host.Leaf(0xD0D5, 0, true); ClassicSpritePalette.BuildBuffer(ram, rom);
            ram[0x692] = 0;
            ram[0x6D9] = 0x3F;
            ram[0x5FA] = 0xFF;
            ram[0x5F8] = 0x86;
            ram[0x5F9] = 0;
            for (int i = 0; i < 0x20; i++) ram[0x696 + i] = ram[0x6B9 + i] = 0x0F;
            for (int i = 6; i < 0x0B; i++) ram[0x696 + i] = ram[0x6B9 + i] = 0xFA;
        }

        /// <summary>
        /// 07:CB5F..CBC6, the paused tail of 07:C615 (E4.8). In league mode (<c>$57</c> bit 7) the presses of pad 1
        /// (<c>$08</c>) are matched against the 15-entry code 07:CBC7 (<c>$06FD</c> = position; a wrong non-empty press
        /// restarts it; the 15th right press requests sound $38). With the code complete (CB92): the score tiles
        /// <c>$05A5..$05AA</c> := $9F $80 $B3 $AC $D0 $BC and <c>$04F1..$04FB</c> (every second byte) := $FF, and the step
        /// ends. Otherwise C647: with <c>$0300</c> bit 0 clear the score tiles show the score (CB07), else they are blank
        /// ($0F).
        /// </summary>
        internal static void Pause(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            if (ram[0x57] >= 0x80)                                              // CB5F..CB62
            {
                int y = ram[0x6FD];
                if (y == 0x0F)                                                  // CB64..CB69 -> CB92
                {
                    ram[0x5AA] = 0xBC; ram[0x5A9] = 0xD0; ram[0x5A8] = 0xAC; ram[0x5A7] = 0xB3;
                    ram[0x5A6] = 0x80; ram[0x5A5] = 0x9F;
                    for (int i = 0x4F1; i <= 0x4FB; i += 2) ram[i] = 0xFF;      // CBB0..CBC1
                    return;                                                     // CBC4 JMP C698
                }
                if (ram[0x08] == ClassicHalfTimeMenu.Read(ram, rom, 0xCBC7 + y))  // CB6B..CB71
                {
                    ram[0x6FD]++;                                               // CB73
                    if (ram[0x6FD] == 0x0F) Sound(ram, rom, host, 0x38);        // CB76..CB7F
                }
                else if (ram[0x08] != 0) ram[0x6FD] = 0;                        // CB85..CB8C
            }
            if ((ram[0x300] & 1) == 0) ScoreTiles(ram);                         // C647..C64E JSR CB07
            else for (int a = 0x5A5; a <= 0x5AA; a++) ram[a] = 0x0F;            // C654..C665
        }

        // 07:CB07: $05AA/$05A9 = team 0's score (tens + $80, or $FF for no tens; units + $80), $05A8/$05A7 = $EE/$EF,
        // $05A6/$05A5 = team 1's score (tens + $80 then units + $80, or units + $80 then $FF).
        private static void ScoreTiles(Span<byte> ram)
        {
            int tens = ram[0x52E] >> 4;
            ram[0x5AA] = (byte)(tens == 0 ? 0xFF : tens + 0x80);
            ram[0x5A9] = (byte)((ram[0x52E] & 0x0F) + 0x80);
            ram[0x5A8] = 0xEE;
            ram[0x5A7] = 0xEF;
            byte units = (byte)((ram[0x52F] & 0x0F) + 0x80);                    // CB56
            if ((ram[0x52F] & 0xF0) != 0) { ram[0x5A6] = (byte)((ram[0x52F] >> 4) + 0x80); ram[0x5A5] = units; }
            else { ram[0x5A6] = units; ram[0x5A5] = 0xFF; }
        }

        /// <summary>
        /// 07:C87B (E4.8): with <c>$5C</c> bit 5 set, <c>$05E2</c> counts the steps while the ball state <c>$0492</c> has
        /// neither bit 7 nor bit 6; when it reaches $80, or as soon as one of those bits is set, bit 5 of <c>$5C</c>,
        /// <c>$055B</c> and <c>$05E2</c> are cleared.
        /// </summary>
        internal static void KickoffDelay(Span<byte> ram)
        {
            if ((ram[0x5C] & 0x20) == 0) return;                                // C87B..C87F
            if ((ram[0x492] & 0xC0) == 0)                                       // C881..C886
            {
                ram[0x5E2]++;                                                   // C888
                if (ram[0x5E2] < 0x80) return;                                  // C88B BPL
            }
            ram[0x5C] &= 0xDF;                                                  // C88D..C891
            ram[0x55B] = 0;                                                     // C893..C895
            ram[0x5E2] = 0;                                                     // C898
        }

        // C62D..C637 (pause: $06FD := 0, sounds 0 and $2D) and C624..C627 (resume: the music $055A) for PauseFlow's change 1 / 2.
        private static void PauseSounds(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, int change)
        {
            if (change == 1)
            {
                ram[0x6FD] = 0;
                Sound(ram, rom, host, 0);
                Sound(ram, rom, host, 0x2D);
            }
            else if (change == 2) Sound(ram, rom, host, ram[0x55A]);
        }

        /// <summary>07:C615: Start toggles pause; otherwise the full play step.</summary>
        private static void Play(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            if (ClassicStepState.Current is { Rules: { } } state)
            {
                PauseSounds(ram, rom, host, Flow.PauseFlow.Step(ram, state));
            }
            else if ((ram[0x08] & 0x10) != 0)
            {
                ram[0x5C] ^= 0x80;
                if (ram[0x5C] >= 0x80)
                {
                    ram[0x6FD] = 0;
                    Sound(ram, rom, host, 0);
                    Sound(ram, rom, host, 0x2D);
                }
                else Sound(ram, rom, host, ram[0x55A]);
            }
            if (ram[0x5C] >= 0x80)
            {
                External(ram, host, 0xDE47);
                host.Leaf(0xCAEE, 0, true); ClassicCamera.Apply(ram);
                host.Leaf(0xCB5F, 0, true); Pause(ram, rom, host);            // C644 JMP CB5F
                return;
            }
            if (ClassicStepState.Current?.Passes.RestartCall == Flow.RestartCalls.Waiting)
                Flow.RestartCalls.Poll(ram, rom);
            External(ram, host, 0xDE0B);
            host.Leaf(0xD6E7, 0, true); ClassicMatchClock.Tick(ram, rom);
            External(ram, host, 0xDE47);
            host.Leaf(0xCAEE, 0, true); ClassicCamera.Apply(ram);
            CallFar(ram, rom, host, 0x1E);
            CallFar(ram, rom, host, 0x17);
            CallFar(ram, rom, host, 0x00);
            Objects(ram, rom, host);
            CallFar(ram, rom, host, 0x15);
            CallFar(ram, rom, host, 0x1B);
            host.Leaf(0xC89C, 0, true); ClassicFieldEvents.Run(ram, rom);
            host.Leaf(0xBECC, 0, true); ClassicMarkers.Run(ram, rom);
            CallFar(ram, rom, host, 0x14);
            CallFar(ram, rom, host, 0x11);
            host.Leaf(0xD073, 0, true); ClassicFade.Step(ram, rom);
        }

        /// <summary>06:BD6A: players 0..11, the second state pass, then the ball.</summary>
        public static void Objects(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            ClassicRam.Validate(ram);
            ClassicStepState.CurrentPasses?.Tick(ram);                  // E17.c: the T358 pass timers and press counters
            ClassicStepState.CurrentSupers?.Tick(ram);                  // E23.b: T358's aerial catch window (12:8EA0)
            ClassicStepState.CurrentSkills?.Tick(ram);                  // E32.c/j: spinner counter and pass from a ball stand
            host.Leaf(0xABB3, 0, true); ClassicLinkedPlayers.CopyCommands(ram);
            if (ClassicStepState.Current is { Rules: { }, Teams: { } records } current) current.Moves.BeforeContacts(ram, records);
            if ((ram[0x57] & 0x20) == 0)
            {
                for (int x = 0; x < 12; x++) Player(ram, rom, host, x);
            }
            else
            {
                host.Leaf(0xABB3, 0, true); ClassicLinkedPlayers.CopyCommands(ram);
                Player(ram, rom, host, ram[0x5CC] & 0x0F);
                Player(ram, rom, host, ((ram[0x5CC] & 1) ^ 1) | 0x0A);
            }
            for (int x = 0; x < 12; x++) { host.Leaf(0xAAC8, x, true); ClassicActionTransition.UpdateState(ram, x, rom); }
            const int ball = 12;
            host.Leaf(0xAB0B, ball, true); ClassicActionTransition.ApplyBallRequestWithWeather(ram, ball, rom);
            BallHandler(ram, rom, host);
            host.Leaf(0x9609, ball, true); ClassicBallMotion.UpdateElectricTimer(ram, ball);
            host.Leaf(0xB8C5, ball, true); ClassicBallBounds.Run(ram, ball, rom);
            if ((ram[0x492] & 0x40) != 0)
            {
                int m = ram[0x465] & 0x7F;
                if (m == 3 || m == 9 || m == 0x14)
                {
                    host.Leaf(0xB217, ball, true); ClassicBallCollision.FindCarrierContact(ram, ball, rom);
                }
            }
            host.Leaf(0xAB52, ball, true); ClassicActionTransition.UpdateBallState(ram, ball, rom);
            host.Leaf(0xEB8C, ball, true); ClassicSpriteOrder.Append(ram, ball, rom);
            host.Leaf(0xD5EF, ball, true);
            int afterPalette = ClassicSpritePalette.SelectForBall(ram, ball, rom); // D0D5 can leave X = 16/32
            host.Leaf(0xB2A4, afterPalette, true); ClassicBallCollision.TouchWeather(ram, afterPalette, rom);
            host.Leaf(0xABDE, afterPalette, true); ClassicLinkedPlayers.SyncPositions(ram);
            if (ClassicStepState.Current is { Rules: { }, Teams: { } sides } step) step.Moves.AfterContacts(ram, sides);
        }

        /// <summary>06:BE32.</summary>
        private static void Player(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, int x)
        {
            host.Leaf(0xAA19, x, true); ClassicActionTransition.ApplyPending(ram, x, rom);
            CallFar(ram, rom, host, 0x02, x);
            bool flight = ClassicStepState.Current is { Rules: { }, Teams: { } teams } step && step.Moves.Advance(ram, x, teams, rom);
            byte lo = ram[0x2C], hi = ram[0x2D];
            ushort handler = ClassicActionTransition.ResolveHandler(ram, x, rom);
            ram[0x2C] = lo; ram[0x2D] = hi; // 802D's pointer writes belong after the schedule boundary
            bool ported = ClassicPlayerMovementTable.TryGet(handler, ram[0x459 + x] & 0x7F, out var run);
            host.Leaf(0x802D, x, ported);
            if (!ported) host.Execute(0x802D, ram, x, 0);
            else
            {
                ClassicActionTransition.ResolveHandler(ram, x, rom);
                if (flight) ClassicAirMovement.Flight(ram, x, rom);
                else run!(ram, x, rom);
            }
            if (ClassicStepState.Current is { Rules: { }, Teams: { } records } current) current.Moves.Attack(ram, x, records, rom);
            host.Leaf(0xB2A4, x, true); ClassicBallCollision.TouchWeather(ram, x, rom);
            host.Leaf(0xEB8C, x, true); ClassicSpriteOrder.Append(ram, x, rom);
        }

        /// <summary>06:8C9D and the selected ball handler.</summary>
        private static void BallHandler(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host)
        {
            const int ball = 12;
            byte lo = ram[0x2C], hi = ram[0x2D];
            ushort handler = ClassicBallPass.ResolveHandler(ram, ball, rom);
            ram[0x2C] = lo; ram[0x2D] = hi;
            bool ported = ClassicBallMovementTable.TryGet(handler, ram[0x459 + ball] & 0x7F, out var run);
            host.Leaf(0x8C9D, ball, ported);
            if (!ported) { host.Execute(0x8C9D, ram, ball, 0); return; }
            ClassicBallPass.ResolveHandler(ram, ball, rom);
            ClassicStepState.Current?.Replay.BeforeBallMovement(ram);
            run!(ram, ball, rom);
        }

        /// <summary>LDA table,Y / STA $2C / LDA table+1,Y / STA $2D before JMP ($2C), with Y = index*2.</summary>
        private static void IndirectTarget(Span<byte> ram, ClassicPrgRom rom, int table, byte index)
        {
            int y = (index << 1) & 0xFF;
            ram[0x2C] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(table + y)));
            ram[0x2D] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(table + y + 1)));
        }

        private static void CallFar(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, int id, int x = 0)
        {
            ushort routine = Far(id);
            if (id == 0x10 || id == 0x05)
            {
                // Both end with 07:EE9A ($4E = 5); the wrapper's bank restore afterwards leaves $4E = 6.
                host.Leaf(routine, x, true);
                if (id == 0x10) ClassicScoreScreenMotion.Prepare(ram, rom);
                else ClassicCrowdSetup.Run(ram, rom);
                ClassicCpuSpace.FarCallEffects(ram, rom, id);
                return;
            }
            if (id == 0x16 || id == 0x15 || id == 0x1E || id == 0x1B || id == 0x14)
            {
                host.Leaf(routine, x, true);
                ClassicCpuSpace.FarCallEffects(ram, rom, id);
                if (id == 0x16) ClassicSpriteBanks.SelectBallBank(ram, rom);
                else if (id == 0x15) ClassicWind.Update(ram, rom);
                else if (id == 0x1B) ClassicCamera.Follow(ram);
                else if (id == 0x14) ClassicSpriteVisibility.Update(ram, ClassicStepState.CurrentRule);
                else ClassicStorm.Update(ram, rom);
                return;
            }
            if (id == 0x2D || id == 0x2E)
            {
                // Nested far calls of $2E leave their own target byte in $F6, so the wrapper's effects come first.
                host.Leaf(routine, x, true);
                ClassicCpuSpace.FarCallEffects(ram, rom, id);
                if (id == 0x2D) ClassicVictoryMotion.Prepare(ram, rom);
                else ClassicVictoryMotion.Step(ram, rom);
                return;
            }
            if (id == 0x17 || id == 0x02)
            {
                host.Leaf(routine, x, true);
                ClassicCpuSpace.FarCallEffects(ram, rom, id);
                if (id == 0x17) ClassicInputDispatcher.Route(ram, rom);
                else ClassicAi.PlayerCue(ram, x, rom);
                return;
            }
            if (id == 0x00)
            {
                // The team step rejects states outside the original tables (an unported case); the
                // whole call then goes to the host so no partial result is ever applied.
                Span<byte> copy = stackalloc byte[ClassicRam.Size];
                ram.CopyTo(copy);
                ClassicCpuSpace.FarCallEffects(copy, rom, id);
                bool ported = true;
                try { ClassicAiTeam.TeamStep(copy, rom); }
                catch (NotSupportedException) { ported = false; }
                host.Leaf(routine, x, ported);
                if (ported) copy.CopyTo(ram);
                else host.Execute(routine, ram, x, 0);
                return;
            }
            host.Leaf(routine, x, false);
            host.Execute(routine, ram, x, 0);
        }

        private static void Sound(Span<byte> ram, ClassicPrgRom rom, IClassicStepHost host, byte id)
        {
            // E42.c.1: all peers run the original driver. Keep the requested field tune in $055A
            // for the local mixer, but use the same fallback as imported tracks in the simulation.
            if (id > 0x50 && id < 0x80 && id == ram[0x55A] && ClassicStepState.Current?.Rules?.Netplay == true)
                id = 4;
            // E14.h.5: with a sound image (T358's music) its tunes $51-$56 too.
            bool ported = id <= 0x50 || (id >= 0x80 && id < 0xFB) || (id <= 0x56 && ClassicStepState.Current?.Sound != null);
            host.Leaf(0xC2E4, 0, ported);
            if (ported) ClassicSoundEffects.Request(ram, id, rom);
            else host.Execute(0xC2E4, ram, 0, id);
        }

        /// <summary>
        /// PPU helpers whose only RAM effect is a register shadow: 07:ECA9 (waits for the NMI, which
        /// clears $4C bit 7 and restores $4F), EE71 ($4C &amp;= $7F), ECC1 ($4D &amp;= $E7), ECCB ($4D |= $18),
        /// EE65 ($4C |= $80), EE7D (CHR R0/R1, $4E = 1), EE9A (CHR R2..R5, $4E = 5).
        /// </summary>
        private static void Shadow(Span<byte> ram, IClassicStepHost host, ushort routine)
        {
            host.Leaf(routine, 0, true);
            switch (routine)
            {
                case 0xECA9: ClassicNmi.Apu?.Store(0x4015, 0x0F); ram[0x4C] &= 0x7F; break;   // ECBA..ECBC: $4015 := $0F
                case 0xEE71: ram[0x4C] &= 0x7F; break;
                case 0xECC1: ram[0x4D] &= 0xE7; break;
                case 0xECCB: ram[0x4D] |= 0x18; break;
                case 0xEE65: ram[0x4C] |= 0x80; break;
                case 0xEE7D: ram[0x4E] = 1; break;
                case 0xEE9A: ram[0x4E] = 5; break;
                default: throw new ArgumentOutOfRangeException(nameof(routine));
            }
        }

        private static void External(Span<byte> ram, IClassicStepHost host, ushort routine, int x = 0)
        {
            host.Leaf(routine, x, false);
            host.Execute(routine, ram, x, 0);
        }
    }
}
