using System;
using System.Collections.Generic;

namespace Kunio.Game.Core.Flow
{
    public enum SkillJump { None, Normal, High }
    public enum SkillAttack { None, Strike, Power, Slide }
    public enum SkillSound { None, Jump, Swing, Hit, HeavyHit }
    public enum SkillEffect { None, Speed, Spark, Shield }

    /// <summary>A movement phase. Direction is relative to the facing at launch.
    /// Speed is the 4-bit profile of 06:99EB. A replacement image uses player palette slots 0..15.</summary>
    public sealed class SkillPhase
    {
        public const int Width = 72, Height = 64, AnchorX = 32, AnchorY = 48;
        public const int MaxSteps = 120;
        private readonly byte[]? _pixels;
        private readonly byte[]? _layers;
        public ReadOnlySpan<byte> Layers => _layers;
        public int Steps { get; }
        public int Direction { get; }
        public int Speed { get; }
        public int Pose { get; }
        public SkillJump Jump { get; }
        public SkillAttack Attack { get; }
        public bool Protected { get; }
        public int Reach { get; }
        public int WidthY { get; }
        public SkillSound Sound { get; }
        public SkillEffect Effect { get; }
        internal byte ContactMovement => Attack switch
        {
            SkillAttack.Strike => 0x22, SkillAttack.Power => 0x19, SkillAttack.Slide => 0x23,
            _ => throw new InvalidOperationException("No attack on this phase.")
        };
        public ReadOnlySpan<byte> Pixels => _pixels;
        public ReadOnlyMemory<byte> Image => _pixels;

        public SkillPhase(int steps, int direction, int speed, int pose = -1, byte[]? pixels = null, SkillJump jump = SkillJump.None,
            SkillAttack attack = SkillAttack.None, bool protectedFromHits = false, int reach = 0, int widthY = 0,
            SkillSound sound = SkillSound.None, SkillEffect effect = SkillEffect.None, byte[]? layers = null)
        {
            if (steps < 1 || steps > MaxSteps || !CustomSkill.ValidDirection(direction) ||
                speed < 0 || speed > 15 || pose < -1 || pose > 255 || (uint)jump > (uint)SkillJump.High)
                throw new ArgumentException("Invalid skill phase.");
            // B3A0 only considers distances below 32 on X and Y. Zero retains the native dimension.
            if ((uint)attack > (uint)SkillAttack.Slide || (uint)reach > 31 || (uint)widthY > 31 ||
                (attack == SkillAttack.None && (reach != 0 || widthY != 0)) ||
                (uint)sound > (uint)SkillSound.HeavyHit || (uint)effect > (uint)SkillEffect.Shield)
                throw new ArgumentException("Invalid skill interaction or effect.");
            if (pixels != null)
            {
                if (pose != -1 || pixels.Length != Width * Height || Array.Exists(pixels, p => p > 15) || !Array.Exists(pixels, p => p != 0))
                    throw new ArgumentException("Invalid skill frame.");
                _pixels = (byte[])pixels.Clone();
            }
            if (layers != null)
            {
                var drawing = Sprites.PixelLayers.DecodeFrame(layers);
                if (pixels == null || !drawing.Flatten().AsSpan().SequenceEqual(pixels))
                    throw new ArgumentException("Skill frame and layers differ.");
                _layers = (byte[])layers.Clone();
            }
            Steps = steps;
            Direction = direction;
            Speed = speed;
            Pose = pose;
            Jump = jump;
            Attack = attack;
            Protected = protectedFromHits;
            Reach = reach;
            WidthY = widthY;
            Sound = sound;
            Effect = effect;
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
        public bool AllowBots { get; }
        public bool Attacks { get; }
        public bool Jumps { get; }
        public IReadOnlyList<SkillPhase> Phases { get; }
        public int Duration { get; }

        public CustomSkill(string name, int characters, int buttons, int direction, bool withBall, bool runOut,
            IEnumerable<SkillPhase> phases, bool inAir = false, bool allowBots = false)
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
            AllowBots = allowBots;
            Attacks = list.Exists(p => p.Attack != SkillAttack.None);
            Jumps = list.Exists(p => p.Jump != SkillJump.None);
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
                (byte)((RunOut ? 1 : 0) | (AllowBots ? 2 : 0)), (byte)Phases.Count });
            foreach (var p in Phases)
            {
                // Sound requests update driver RAM. Purely visual effects belong to the artwork hash.
                bool extra = p.Attack != SkillAttack.None || p.Protected || p.Sound != SkillSound.None;
                b.AddRange(new[] { (byte)p.Steps, (byte)p.Direction, (byte)(p.Speed | (int)p.Jump << 4 | (extra ? 128 : 0)) });
                if (extra) b.AddRange(new[] { (byte)p.Attack, (byte)(p.Protected ? 1 : 0), (byte)p.Reach, (byte)p.WidthY, (byte)p.Sound });
            }
        }
    }
}
