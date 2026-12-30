using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Pad poll, literal ports:
    /// <list type="bullet">
    /// <item><c>07:EDCD</c>: reads all four pads through 07:EE06 until two consecutive reads
    /// agree. Pads 1/2 come from bit 0 of $4016/$4017 into $08/$09, pads 3/4 from bit 1 into
    /// $0C/$0D (copied to $0A/$0B). Then for each pad: hold $04+i = raw, press $08+i = raw
    /// &amp; ~previous hold. $0C/$0D keep the raw pads 3/4.</item>
    /// <item><c>07:CEA0</c>: while pad 3 has a new Select press ($0A bit 5) the game freezes and
    /// re-polls once per frame until another pad 3 Select press, then clears $51. A host gives one set of pads per
    /// step, so the freeze spans steps: <see cref="FreezeFrame"/> is one pass of the loop and
    /// <see cref="ClassicStepState.Pad3Freeze"/> carries "inside the loop" to the next step (E4.10).</item>
    /// </list>
    /// A pad byte is the 8 bits in read order: A, B, Select, Start, Up, Down, Left, Right (bit 7..0).
    /// The host supplies one stable value per poll, so the agreement loop ends after its first
    /// comparison; the bytes it pushes are on the stack page and are not modelled.
    /// </summary>
    /// <summary>
    /// What a logic step leaves besides RAM. On the console the pad 3 freeze (07:CEA0) is a CPU position inside a loop
    /// rather than a RAM value, so a step that ends inside it says so here. Part of a match snapshot
    /// (<see cref="ClassicMatch.SaveState"/>).
    /// </summary>
    public sealed class ClassicStepState
    {
        /// <summary>Optional local output. The step owner clears it before running a new step.</summary>
        public System.Collections.Generic.List<MatchFact>? Facts { get; set; }

        /// <summary>The next step continues the 07:CEA0 loop instead of starting at 07:C478.</summary>
        public bool Pad3Freeze { get; set; }

        /// <summary>The match's visibility rule (E11.g). A setting of the match, not changed by the steps.</summary>
        public ClassicViewRule ViewRule { get; set; }

        private Flow.MatchRules? _rules;

        /// <summary>The match's rules (E13.d); null: the original's. A setting of the match, not changed by the steps.</summary>
        public Flow.MatchRules? Rules
        {
            get => _rules;
            set
            {
                _rules = value;
                if (value != null) Replay.Configure(value.ReplaySeconds, value.ReplaySlowdown);
            }
        }

        /// <summary>The classic campaign has no MatchRules. Its local rate changes only the field wait.</summary>
        public int ClassicSimulationFps { get; set; } = 20;

        /// <summary>The playable local career opts into centre ground passes without replacing its ROM menus or other rules.
        /// Off by default so reference traces keep their original trajectory. Fixed for a match, outside snapshots.</summary>
        public bool ClassicCareerGroundPass { get; set; }

        /// <summary>Enable solo Select switching, restart calls and the pause picture in a playable career, outside ROM comparisons.</summary>
        public bool PlayableCareer { get; set; }
        public bool CareerGoalReplays { get; set; }
        public Flow.GoalReplay Replay { get; } = new Flow.GoalReplay();
        public bool ReplayEnabled => Rules?.GoalReplays ?? (PlayableCareer && CareerGoalReplays);

        public bool FieldPaused(ReadOnlySpan<byte> ram) => Pause != 0 || PlayableCareer && ClassicImage.From(ram).MatchFlags >= 0x80;

        /// <summary>E14.h.5: the sound data the driver reads (<see cref="ClassicSoundImage"/>); null: the ROM's. A setting of the match.</summary>
        public ClassicSoundImage? Sound { get; set; }

        /// <summary>The last step ended a half that is followed by another one: the next step is its kickoff setup.</summary>
        public bool HalfBreak { get; set; }

        /// <summary>The pause of a match with rules (<see cref="Flow.PauseFlow"/>); 0: not paused.</summary>
        public byte Pause { get; set; }

        /// <summary>The number of the shootout's next kick in a match with rules (<see cref="Flow.Penalties"/>); 0 outside a shootout.</summary>
        public byte Kick { get; set; }

        /// <summary>E17.c: the T358 hack's passes in a match with rules (<see cref="Flow.T358Passes"/>).</summary>
        public Flow.T358Passes Passes { get; } = new Flow.T358Passes();

        /// <summary>E23.b: the T358 hack's super shot state in a match with <see cref="Flow.ShotRule.Hack"/> (<see cref="Flow.T358Supers"/>).</summary>
        public Flow.T358Supers Supers { get; } = new Flow.T358Supers();

        /// <summary>E32.c: the T358 hack's skill state in a match with <see cref="Flow.SkillRule.Hack"/> (<see cref="Flow.T358Skills"/>).</summary>
        public Flow.T358Skills Skills { get; } = new Flow.T358Skills();
        public Flow.CustomSkillState Moves { get; } = new Flow.CustomSkillState();

        /// <summary>E7.i: the team records of the two sides (index 0 left, 1 right; research/notes/TEAM_DATA.md); null: the original's
        /// team-indexed tables are read. A setting of the match, not changed by the steps, not in snapshots.</summary>
        public TeamRecord[]? Teams
        {
            get => _teams;
            set { _teams = value; CustomSupers = Shots.SuperTable.ForTeams(value); }
        }

        private TeamRecord[]? _teams;

        /// <summary>E27.f: the custom supers of the two records (ids from $31, <see cref="Shots.SuperTable"/>), rebuilt when
        /// <see cref="Teams"/> is set; null: no custom super, every id reads the ROM. A setting, not in snapshots.</summary>
        public Shots.SuperTable? CustomSupers { get; set; }

        /// <summary>E6.b: the humans of a match outside the four-pad line-up (<see cref="Flow.HumanControl"/>); null: the classic line-up,
        /// whose pads are the RAM's four. Part of the snapshot while set.</summary>
        public Flow.HumanControl? Humans { get; set; }

        /// <summary>The passes of the step running on this thread, when its match has rules; null otherwise.</summary>
        internal static Flow.T358Passes? CurrentPasses => t_current is { Rules: { } } state ? state.Passes : null;

        /// <summary>E23.b: the T358 super shot state of the step running on this thread, when its match has rules with
        /// <see cref="Flow.ShotRule.Hack"/>; null otherwise.</summary>
        internal static Flow.T358Supers? CurrentSupers => t_current is { Rules: { ShotRule: Flow.ShotRule.Hack } } state ? state.Supers : null;

        /// <summary>E32.c: the T358 skill state of the step running on this thread, when its match has rules with
        /// <see cref="Flow.SkillRule.Hack"/>; null otherwise (the original's skills).</summary>
        internal static Flow.T358Skills? CurrentSkills => t_current is { Rules: { SkillRule: Flow.SkillRule.Hack } } state ? state.Skills : null;

        /// <summary>X high byte ($0327+X, the 256 px page) of the object behind each footprint queue slot $05E8/$05EC
        /// written this step (07:D7FA). The queue's PPU address keeps only the column inside a 32-column name table;
        /// with the page the presentation finds the field column (E11.b). Output, not state.</summary>
        public byte[] FootprintPages { get; } = new byte[4];

        [ThreadStatic] private static ClassicStepState? t_current;

        /// <summary>The state of the step running on this thread (set by <see cref="ClassicMatchStep.Run(Span{byte}, ClassicPrgRom, IClassicStepHost, ClassicApu?, IClassicFrameSink?, ClassicStepState?)"/>).</summary>
        internal static ClassicStepState? Current => t_current;

        /// <summary>The rule of the step running on this thread; <see cref="ClassicViewRule.Classic"/> outside a step.</summary>
        internal static ClassicViewRule CurrentRule => t_current?.ViewRule ?? ClassicViewRule.Classic;

        internal static Scope Enter(ClassicStepState? state) => new Scope(state);

        internal readonly struct Scope : IDisposable
        {
            private readonly ClassicStepState? _previous;

            public Scope(ClassicStepState? state)
            {
                _previous = t_current;
                t_current = state;
            }

            public void Dispose() => t_current = _previous;
        }
    }

    public static class ClassicPadPoll
    {
        public const int PadCount = 4;

        /// <summary>07:EDCD with the four raw pad bytes.</summary>
        public static void Poll(Span<byte> ram, ReadOnlySpan<byte> pads)
        {
            var window = new Flow.ClassicPadWindow(ram);
            if (pads.Length != PadCount) throw new ArgumentException("Four pad bytes are required.", nameof(pads));
            var holds = window.Holds;
            var presses = window.Presses;
            var lastTwo = window.RawPadsThreeAndFour;
            // Preserve the read order even when a host passes a slice of this image.
            presses[0] = pads[0]; presses[1] = pads[1];
            lastTwo[0] = pads[2]; lastTwo[1] = pads[3];
            presses[2] = pads[2]; presses[3] = pads[3];
            for (int i = PadCount - 1; i >= 0; i--)
            {
                byte raw = presses[i];
                presses[i] = (byte)((raw ^ holds[i]) & raw);
                holds[i] = raw;
            }
        }

        internal static bool Pad3SelectPressed(ReadOnlySpan<byte> ram) =>
            (Flow.ClassicPadWindow.Pressed(ram, 2) & 0x20) != 0;

        /// <summary>07:CEA0 as one loop: for hosts whose <see cref="IClassicStepHost.ReadPads"/> returns the next frame's
        /// pads on every call (tests). Every pass is <see cref="FreezeFrame"/>.</summary>
        public static void DebugFreeze(Span<byte> ram, IClassicStepHost host)
        {
            ClassicRam.Validate(ram);
            if (host is null) throw new ArgumentNullException(nameof(host));
            if (!Pad3SelectPressed(ram)) return;
            while (!FreezeFrame(ram, host)) { }
        }

        /// <summary>
        /// One pass of the 07:CEA0 loop: CEA6..CEAC wait for the NMI (one frame: the frame sink, weather and sound driver
        /// as at any wait), CEAE polls the pads (07:EDCD), CEB1..CEB5 test pad 3's new Select press. Returns true when it
        /// is there; then CEB7..CEB9 clear $51 and the step goes on at 07:C482.
        /// </summary>
        public static bool FreezeFrame(Span<byte> ram, IClassicStepHost host)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (host is null) throw new ArgumentNullException(nameof(host));
            ClassicNmi.Frame(ram);
            Span<byte> pads = stackalloc byte[PadCount];
            host.ReadPads(pads);
            Poll(ram, pads);
            if (!Pad3SelectPressed(ram)) return false;
            cpu.FrameDelay = 0;
            return true;
        }
    }
}
