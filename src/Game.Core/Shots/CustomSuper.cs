using System;
using System.Collections.Generic;
using System.Linq;

namespace Kunio.Game.Core.Shots
{
    /// <summary>E27.f: when a custom super's phase hands over to the next one.</summary>
    public enum PhaseEnd : byte
    {
        /// <summary>After <see cref="SuperPhase.Frames"/> frames (the original's timer 04:BD5E below $80).</summary>
        Frames,

        /// <summary>After the frames the ball needs to reach a fixed X ahead of the shooter's side, /8 (04:BC7F, timer $80 and above).</summary>
        Distance,

        /// <summary>When the ball touches the ground (timer 0 and the next link's bit 7, subtype 9 of the original).</summary>
        Landing,
    }

    /// <summary>E27.f: what a phase's ball frames do after their last step.</summary>
    public enum FramesEnd : byte
    {
        /// <summary>Start again (script command <c>$FE</c>, or <c>$FC</c> past the phase's sound).</summary>
        Loop,

        /// <summary>Keep the last look until the phase ends (a step of duration 0).</summary>
        Hold,

        /// <summary>The phase ends with its frames (<c>$FF</c>: the end handler 04:BCE3 follows the chain, as many original scripts do).</summary>
        Next,
    }

    /// <summary>E27.f: one step of a phase's ball frames: the look written to the ball's animation byte (<c>$74</c>+12) for
    /// <see cref="Ticks"/> frames, and an optional sound requested when the step starts (script command <c>$F1</c>; 0 = none).</summary>
    public readonly struct SuperStep : IEquatable<SuperStep>
    {
        public SuperStep(int ticks, int look, int sound = 0)
        {
            Ticks = ticks; Look = look; Sound = sound;
        }

        /// <summary>1-239 frames (script bytes $F0-$FF are commands).</summary>
        public int Ticks { get; }

        /// <summary>0-255: with the super's own art the look's cell; without art the original ball frame (bit 7 = not mirrored).</summary>
        public int Look { get; }

        /// <summary>0 or a sound effect id 1-255 (the game's existing sounds).</summary>
        public int Sound { get; }

        public bool Equals(SuperStep other) => Ticks == other.Ticks && Look == other.Look && Sound == other.Sound;
        public override bool Equals(object? obj) => obj is SuperStep s && Equals(s);
        public override int GetHashCode() => (Ticks * 397 ^ Look) * 397 ^ Sound;
    }

    /// <summary>
    /// E27.f: one phase of a custom super, built of the parts the original's subtypes are made of (research/notes/SHOT_DATA.md §1, §2,
    /// developer 2026-12-15: "base subtypes split into parts"): every phase re-aims at the goal (04:BB1E) from where the ball is, then
    /// takes its own planar speed (06:9867 factor, 0 = the ball stands), vertical speed (<c>$042E</c>), gravity (<c>$043C</c>), an aim
    /// offset, a duration, a duel strength and the speed clamp on or off. The values are bytes of the same RAM the classic supers write.
    /// </summary>
    public sealed class SuperPhase
    {
        public const int MaxSpeed = 32, MaxLift = 32, MaxAim = 0x200, MaxFrames = 127, MaxTicks = 239;

        /// <summary>Planar speed factor toward the aim point: 0 stands, 4 half, 8 the original shot speed, 16 double (subtype 3).</summary>
        public int Speed { get; set; } = 8;

        /// <summary>Vertical speed whole units, signed (-8 dives as subtype 1, 6 hops as subtype 9).</summary>
        public int Lift { get; set; }

        /// <summary>Gravity per frame in 1/256 units (the original: 128 for every subtype); 0 = the ball keeps its height speed.</summary>
        public int Gravity { get; set; } = 0x80;

        /// <summary>Offset of the aim point from the goal, field units: X toward the goal (mirrored for a left shot), Y down the field.</summary>
        public int AimX { get; set; }

        /// <inheritdoc cref="AimX"/>
        public int AimY { get; set; }

        public PhaseEnd End { get; set; } = PhaseEnd.Frames;

        /// <summary>1-127: the phase's frames when <see cref="End"/> is <see cref="PhaseEnd.Frames"/>.</summary>
        public int Frames { get; set; } = 16;

        /// <summary>After the duration, the next phase waits until the ball is on the ground (bit 7 of the original's next byte).</summary>
        public bool WaitTouchdown { get; set; }

        /// <summary>1 or 2: a defender's duel class against the ball (ClassicBallContact: subtype 1-3 class 1, 4 and above class 2).</summary>
        public int Strength { get; set; } = 2;

        /// <summary>The ball's planar speed is clamped (06:A187); off as subtype 3 does.</summary>
        public bool SpeedLimit { get; set; } = true;

        /// <summary>The index of the next phase (loops allowed), -1 = the super ends (the ordinary flight goes on).</summary>
        public int Next { get; set; } = -1;

        /// <summary>0 or a sound effect requested when the phase starts.</summary>
        public int Sound { get; set; }

        public List<SuperStep> Steps { get; } = new List<SuperStep>();

        public FramesEnd After { get; set; } = FramesEnd.Loop;

        /// <summary>The step a <see cref="FramesEnd.Loop"/> starts again from (the original's <c>$FC</c> target; 0 = <c>$FE</c>).</summary>
        public int LoopFrom { get; set; }

        /// <summary>The subtype written to <c>$0510</c>: the original's values whose behaviour matches the strength and clamp.</summary>
        public byte Subtype => Strength >= 2 ? (byte)4 : SpeedLimit ? (byte)1 : (byte)3;

        public SuperPhase Clone()
        {
            var p = new SuperPhase
            {
                Speed = Speed, Lift = Lift, Gravity = Gravity, AimX = AimX, AimY = AimY, End = End, Frames = Frames, WaitTouchdown = WaitTouchdown,
                Strength = Strength, SpeedLimit = SpeedLimit, Next = Next, Sound = Sound, After = After, LoopFrom = LoopFrom,
            };
            p.Steps.AddRange(Steps);
            return p;
        }

        /// <summary>The first problem of the phase's values (null: valid); <paramref name="phases"/> bounds <see cref="Next"/>.</summary>
        public string? Problem(int phases)
        {
            if (Speed < 0 || Speed > MaxSpeed) return $"speed {Speed} outside 0-{MaxSpeed}";
            if (Lift < -MaxLift || Lift > MaxLift) return $"lift {Lift} outside -{MaxLift}..{MaxLift}";
            if (Gravity < 0 || Gravity > 255) return $"gravity {Gravity} outside 0-255";
            if (AimX < -MaxAim || AimX > MaxAim || AimY < -MaxAim || AimY > MaxAim) return $"aim offset outside ±{MaxAim}";
            if (End == PhaseEnd.Frames && (Frames < 1 || Frames > MaxFrames)) return $"frames {Frames} outside 1-{MaxFrames}";
            if (!Enum.IsDefined(typeof(PhaseEnd), End) || !Enum.IsDefined(typeof(FramesEnd), After)) return "unknown end";
            if (Strength < 1 || Strength > 2) return $"strength {Strength} outside 1-2";
            if (Next < -1 || Next >= phases) return $"next {Next} is not a phase";
            if (Sound < 0 || Sound > 255) return $"sound {Sound} outside 0-255";
            if (Steps.Count == 0) return "no ball frames";
            if (LoopFrom < 0 || LoopFrom >= Steps.Count) return $"loop from step {LoopFrom} is not a step";
            foreach (SuperStep s in Steps)
            {
                if (s.Ticks < 1 || s.Ticks > MaxTicks) return $"ticks {s.Ticks} outside 1-{MaxTicks}";
                if (s.Look < 0 || s.Look > 255) return $"look {s.Look} outside 0-255";
                if (s.Sound < 0 || s.Sound > 255) return $"sound {s.Sound} outside 0-255";
            }
            return null;
        }

        /// <summary>The ball frames as an original shot script (07:CEBD commands): <c>$F1</c> sound, (ticks, look) steps, then
        /// <c>$FE</c>/<c>$FC</c> loop, a hold step (duration 0) or <c>$FF</c>.</summary>
        public byte[] Script()
        {
            var b = new List<byte>();
            var pairs = new List<int>();
            if (Sound != 0) { b.Add(0xF1); b.Add((byte)Sound); }
            foreach (SuperStep s in Steps)
            {
                pairs.Add(b.Count / 2);
                if (s.Sound != 0) { b.Add(0xF1); b.Add((byte)s.Sound); }
                b.Add((byte)s.Ticks); b.Add((byte)s.Look);
            }
            switch (After)
            {
                case FramesEnd.Loop:
                    int target = pairs[LoopFrom < pairs.Count ? LoopFrom : 0];
                    if (target == 0) { b.Add(0xFE); b.Add(0); }
                    else { b.Add(0xFC); b.Add((byte)target); }
                    break;
                case FramesEnd.Hold:
                    b.Add(0); b.Add((byte)Steps[Steps.Count - 1].Look);
                    break;
                default:
                    b.Add(0xFF); b.Add(0);
                    break;
            }
            return b.ToArray();
        }

        internal void Canonical(List<byte> b)
        {
            b.AddRange(new[] { (byte)Speed, (byte)Lift, (byte)Gravity, (byte)AimX, (byte)(AimX >> 8), (byte)AimY, (byte)(AimY >> 8),
                (byte)End, (byte)Frames, (byte)(WaitTouchdown ? 1 : 0), (byte)Strength, (byte)(SpeedLimit ? 1 : 0), (byte)Next,
                (byte)Sound, (byte)After, (byte)LoopFrom, (byte)Steps.Count });
            foreach (SuperStep s in Steps) b.AddRange(new[] { (byte)s.Ticks, (byte)s.Look, (byte)s.Sound });
        }
    }

    /// <summary>
    /// E27.f: a super of a mod (docs/CONTENT_PACKS.md §3.6 "Custom supers"): up to <see cref="MaxPhases"/> phases, the first one runs
    /// first. <see cref="Key"/> is its stable id (<c>&lt;pack&gt;/&lt;id&gt;</c>); two characters naming the same key share the ids.
    /// </summary>
    public sealed class CustomSuper
    {
        public const int MaxPhases = 6;

        public CustomSuper(string key) => Key = key ?? throw new ArgumentNullException(nameof(key));

        public string Key { get; }

        public List<SuperPhase> Phases { get; } = new List<SuperPhase>();

        /// <summary>The sound when the super starts (04:BC5F's place); 0 = the original's sound of ids 4 and above.</summary>
        public int StartSound { get; set; }

        /// <summary>The ball frames' looks are cells of the super's own art (presentation); false: the original ball frames.</summary>
        public bool OwnArt { get; set; }

        public string? Problem()
        {
            if (Phases.Count == 0 || Phases.Count > MaxPhases) return $"{Phases.Count} phases (1-{MaxPhases})";
            if (StartSound < 0 || StartSound > 255) return $"start sound {StartSound} outside 0-255";
            for (int i = 0; i < Phases.Count; i++)
                if (Phases[i].Problem(Phases.Count) is { } p) return $"phase {i + 1}: {p}";
            return null;
        }

        public CustomSuper Clone(string? key = null)
        {
            var s = new CustomSuper(key ?? Key) { StartSound = StartSound, OwnArt = OwnArt };
            s.Phases.AddRange(Phases.Select(p => p.Clone()));
            return s;
        }

        /// <summary>The values in a fixed order (gameplay hash, comparisons).</summary>
        public byte[] Canonical()
        {
            var b = new List<byte>();
            foreach (char c in Key) { b.Add((byte)c); b.Add((byte)(c >> 8)); }
            b.Add(0); b.Add((byte)StartSound); b.Add((byte)(OwnArt ? 1 : 0)); b.Add((byte)Phases.Count);
            foreach (SuperPhase p in Phases) p.Canonical(b);
            return b.ToArray();
        }
    }

    /// <summary>
    /// E27.f: the custom supers of a match as rows of the original's tables (SHOT_DATA.md §6): ids from <see cref="FirstId"/>, one per
    /// phase, in the order the supers are given (side 0's roster rows, then side 1's; a key given twice is allocated once). Core reads a
    /// custom id's subtype, physics, timer, next link and script here; classic ids keep reading the ROM (and T358's links), so a match
    /// without custom supers is byte-equal. Built once per match from its team records; a setting, not in snapshots.
    /// </summary>
    public sealed class SuperTable
    {
        public const int FirstId = 0x31, LastId = 0x7E;

        private readonly Row?[] _rows = new Row?[0x80];
        private readonly Dictionary<string, int> _first = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<CustomSuper> _supers = new List<CustomSuper>();

        public SuperTable(IEnumerable<CustomSuper> supers)
        {
            if (supers is null) throw new ArgumentNullException(nameof(supers));
            int next = FirstId;
            foreach (CustomSuper s in supers)
            {
                if (s is null || _first.ContainsKey(s.Key)) continue;
                if (s.Problem() is { } problem) throw new ArgumentException($"Custom super {s.Key}: {problem}.", nameof(supers));
                if (next + s.Phases.Count - 1 > LastId) throw new InvalidOperationException("The match's custom supers need more than 78 ids.");
                _first[s.Key] = next;
                _supers.Add(s.Clone());
                for (int i = 0; i < s.Phases.Count; i++)
                {
                    SuperPhase p = s.Phases[i];
                    int link = p.Next < 0 ? 0 : next + p.Next;
                    bool wait = p.WaitTouchdown || p.End == PhaseEnd.Landing;
                    _rows[next + i] = new Row(
                        subtype: p.Subtype,
                        next: (byte)(link | (wait ? 0x80 : 0)),
                        speed: (byte)p.Speed,
                        lift: (byte)p.Lift,
                        gravity: (byte)p.Gravity,
                        timer: p.End == PhaseEnd.Distance ? (byte)0x80 : p.End == PhaseEnd.Landing ? (byte)0 : (byte)p.Frames,
                        unclamped: !p.SpeedLimit,
                        aimX: p.AimX, aimY: p.AimY,
                        startSound: (byte)s.StartSound,
                        script: p.Script());
                }
                next += s.Phases.Count;
            }
        }

        /// <summary>The table of a match's two team records (null when neither has a custom super).</summary>
        public static SuperTable? ForTeams(IReadOnlyList<TeamRecord>? teams)
        {
            if (teams is null) return null;
            var supers = new List<CustomSuper>();
            foreach (TeamRecord t in teams)
                for (int row = 0; row < TeamRecord.Rows; row++)
                    if (t?.CustomSuper(row) is { } s) supers.Add(s);
            return supers.Count == 0 ? null : new SuperTable(supers);
        }

        /// <summary>The supers in allocation order (copies made when the table was built).</summary>
        public IReadOnlyList<CustomSuper> Supers => _supers;

        /// <summary>The id of the first phase of the super with <paramref name="key"/>, -1 when it is not in the table.</summary>
        public int IdOf(string key) => _first.TryGetValue(key, out int id) ? id : -1;

        /// <summary>The super and phase index of custom id <paramref name="id"/> (bit 7 ignored); false for a classic id.</summary>
        public bool Find(int id, out CustomSuper? super, out int phase)
        {
            id &= 0x7F;
            super = null; phase = -1;
            if (_rows[id] is null) return false;
            foreach (CustomSuper s in _supers)
            {
                int first = _first[s.Key];
                if (id >= first && id < first + s.Phases.Count) { super = s; phase = id - first; return true; }
            }
            return false;
        }

        public bool IsCustom(int id) => _rows[id & 0x7F] != null;

        internal Row? Get(int id) => _rows[id & 0x7F];

        /// <summary>Of the step running on this thread (<see cref="ClassicStepState.CustomSupers"/>), null when there is none.</summary>
        internal static Row? Current(int id) => ClassicStepState.Current?.CustomSupers?.Get(id);

        internal sealed class Row
        {
            public Row(byte subtype, byte next, byte speed, byte lift, byte gravity, byte timer, bool unclamped, int aimX, int aimY,
                byte startSound, byte[] script)
            {
                Subtype = subtype; Next = next; Speed = speed; Lift = lift; Gravity = gravity; Timer = timer; Unclamped = unclamped;
                AimX = aimX; AimY = aimY; StartSound = startSound; Script = script;
            }

            public byte Subtype { get; }
            public byte Next { get; }
            public byte Speed { get; }
            public byte Lift { get; }
            public byte Gravity { get; }
            public byte Timer { get; }
            public bool Unclamped { get; }
            public int AimX { get; }
            public int AimY { get; }
            public byte StartSound { get; }
            public byte[] Script { get; }
        }
    }
}
