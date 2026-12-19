using System;
using System.Collections.Generic;

namespace Kunio.Game.Core.Flow
{
    public enum SkillJump { None, Normal, High }

    /// <summary>A movement phase. Direction is relative to the facing at launch.
    /// Speed is the 4-bit profile of 06:99EB. A replacement image uses player palette slots 0..15.</summary>
    public sealed class SkillPhase
    {
        public const int Width = 72, Height = 64, AnchorX = 32, AnchorY = 48;
        public const int MaxSteps = 120;
        private readonly byte[]? _pixels;
        public int Steps { get; }
        public int Direction { get; }
        public int Speed { get; }
        public int Pose { get; }
        public SkillJump Jump { get; }
        public ReadOnlySpan<byte> Pixels => _pixels;

        public SkillPhase(int steps, int direction, int speed, int pose = -1, byte[]? pixels = null, SkillJump jump = SkillJump.None)
        {
            if (steps < 1 || steps > MaxSteps || !CustomSkill.ValidDirection(direction) ||
                speed < 0 || speed > 15 || pose < -1 || pose > 255 || (uint)jump > (uint)SkillJump.High)
                throw new ArgumentException("Invalid skill phase.");
            if (pixels != null)
            {
                if (pose != -1 || pixels.Length != Width * Height || Array.Exists(pixels, p => p > 15) || !Array.Exists(pixels, p => p != 0))
                    throw new ArgumentException("Invalid skill frame.");
                _pixels = (byte[])pixels.Clone();
            }
            Steps = steps;
            Direction = direction;
            Speed = speed;
            Pose = pose;
            Jump = jump;
        }
    }

    /// <summary>Immutable mod data shared by both sides of a rollback. One bit per team character.</summary>
    public sealed class CustomSkill
    {
        public const int MaxSkills = 16, MaxPhases = 32;
        public string Name { get; }
        public int Characters { get; }
        public int Buttons { get; }
        public int Direction { get; }
        public bool WithBall { get; }
        public bool InAir { get; }
        public bool RunOut { get; }
        public IReadOnlyList<SkillPhase> Phases { get; }
        public int Duration { get; }

        public CustomSkill(string name, int characters, int buttons, int direction, bool withBall, bool runOut,
            IEnumerable<SkillPhase> phases, bool inAir = false)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 40 || Array.Exists(name.ToCharArray(), char.IsControl) ||
                characters < 0 || characters > 63 || (buttons != 64 && buttons != 128 && buttons != 192) || !ValidDirection(direction))
                throw new ArgumentException("Invalid skill name, characters or trigger.");
            var list = new List<SkillPhase>(phases);
            if (list.Count == 0 || list.Count > MaxPhases || list.Contains(null!))
                throw new ArgumentException("Invalid phase count.");
            if (inAir && list.Exists(p => p.Jump != SkillJump.None))
                throw new ArgumentException("A skill starting in midair cannot launch another jump.");
            Name = name;
            Characters = characters;
            Buttons = buttons;
            Direction = direction;
            WithBall = withBall;
            InAir = inAir;
            RunOut = runOut;
            Phases = list.AsReadOnly();
            foreach (var phase in list) Duration += phase.Steps;
        }

        internal static bool ValidDirection(int d) => d >= 0 && d <= 10 && (d & 3) != 3;
        public SkillPhase? At(int step) => At(step, out _);

        internal SkillPhase? At(int step, out int phaseStep)
        {
            phaseStep = step;
            if (step < 0) return null;
            foreach (var phase in Phases)
            {
                if (phaseStep < phase.Steps) return phase;
                phaseStep -= phase.Steps;
            }
            return null;
        }

        public static void ValidateSet(IReadOnlyList<CustomSkill> list)
        {
            if (list.Count > MaxSkills) throw new ArgumentException("Too many custom skills.");
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i] ?? throw new ArgumentException("Missing skill.");
                for (int j = 0; j < i; j++)
                {
                    var b = list[j];
                    if (a.Name == b.Name || ((a.Characters & b.Characters) != 0 && a.WithBall == b.WithBall &&
                        a.InAir == b.InAir && a.Buttons == b.Buttons && a.Direction == b.Direction))
                        throw new ArgumentException("Duplicate skill name or overlapping skill triggers.");
                }
            }
        }

        internal void Canonical(List<byte> b)
        {
            // Names and artwork do not change simulation.
            // Use previously zero bits so existing ground-only definitions keep their canonical bytes.
            b.AddRange(new[] { (byte)Characters, (byte)Buttons, (byte)Direction, (byte)((WithBall ? 1 : 0) | (InAir ? 2 : 0)),
                (byte)(RunOut ? 1 : 0), (byte)Phases.Count });
            foreach (var p in Phases)
                b.AddRange(new[] { (byte)p.Steps, (byte)p.Direction, (byte)(p.Speed | (int)p.Jump << 4) });
        }
    }
}
