using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>One cursor per field object. Inputs go through the standard pad window, including remote humans.</summary>
    public sealed class CustomSkillState
    {
        private const int Objects = 12;
        public const int Size = 4 * Objects;
        private readonly byte[] _state = new byte[Size];
        // Bit 6 in the roster/facing byte records one resolved hit for the current phase.
        private const int Hit = 0x40, Character = 0x3F;
        // Recomputed before the object loop. Neither value carries between steps.
        private int _protected, _wasJumping;
        private static readonly ClassicRomAddress Angles = ClassicRomAddress.Source(4, 0xB727);

        public bool Active
        {
            get
            {
                for (int x = 0; x < Objects; x++) if (_state[x] != 0) return true;
                return false;
            }
        }

        public void Clear()
        {
            Array.Clear(_state, 0, Size);
            _protected = _wasJumping = 0;
        }
        internal void Save(Span<byte> dest) => _state.AsSpan().CopyTo(dest);
        internal void Load(ReadOnlySpan<byte> src)
        {
            if (src.Length != Size) throw new ArgumentException("Invalid skill cursor size.");
            for (int x = 0; x < Objects; x++)
            {
                int id = src[x], character = src[Objects + x], age = src[2 * Objects + x] | src[3 * Objects + x] << 8;
                if (id > CustomSkill.MaxSkills || (character & Character) >= 12 || age > SkillPhase.MaxSteps * CustomSkill.MaxPhases ||
                    ((character & Hit) != 0 && age == 0) ||
                    (id == 0 && (character | age) != 0))
                    throw new ArgumentException("Invalid skill cursor.");
            }
            src.CopyTo(_state);
            _protected = _wasJumping = 0;
        }

        private int Age(int x) => _state[2 * Objects + x] | _state[3 * Objects + x] << 8;
        private void Stop(int x)
        {
            _state[x] = _state[Objects + x] = _state[2 * Objects + x] = _state[3 * Objects + x] = 0;
            _protected &= ~(1 << x);
        }

        private void Start(ReadOnlySpan<byte> ram, int x, int index)
        {
            _state[x] = (byte)(index + 1);
            _state[Objects + x] = (byte)(ram[0x532 + x] | (ram[0x4A3 + x] & 128));
        }

        // Only controllable jumps can be redirected. Being knocked into the air is not a jump.
        private static bool Jumping(ReadOnlySpan<byte> ram, int x)
        {
            int m = ram[0x459 + x] & 127;
            return (ram[0x486 + x] & 0x80) != 0 && (m == 0x30 || m == 0x57 || m == 0x52);
        }

        private bool CanAct(ReadOnlySpan<byte> ram, int x)
        {
            int m = ram[0x459 + x] & 127;
            return ram[0x58] == 0 && ram[0x59] == 2 && (ram[0x57] & 0x20) == 0 && ram[0x5C] == 0
                && (ram[0x486 + x] & 0x30) == 0 && (Jumping(ram, x) ||
                    (ram[0x486 + x] < 128 && (m == 1 || m == 0x20 || m == 0x21 || m == 0x0F || (m == 2 && _state[x] != 0))));
        }

        private static bool HasBall(ReadOnlySpan<byte> ram, int x) =>
            (ram[0x492] & 0x40) != 0 && ram[0x4D6] == x;

        private static int Relative(int direction, int facing) =>
            (facing & 128) != 0 && (direction & 3) != 0 ? direction ^ 3 : direction;

        // Only a new button edge with the exact combination claims a normal action.
        internal bool Route(Span<byte> ram, int pad, int x, TeamRecord[] teams, ClassicPrgRom rom)
        {
            var skills = teams[x & 1].CustomSkills;
            if (skills.Count == 0 || !CanAct(ram, x)) return false;
            int queued = ram[0x479 + x];
            if (queued < 128 && queued != 1 && queued != 0x20 && queued != 0x21) return false;
            int held = ram[4 + pad], character = ram[0x532 + x];
            bool pressed = (ram[8 + pad] & 0xC0) != 0;
            bool air = Jumping(ram, x);
            if (_state[x] != 0)
            {
                int index = _state[x] - 1;
                if (index >= skills.Count || (_state[Objects + x] & Character) != character ||
                    skills[index].WithBall != HasBall(ram, x) ||
                    (pressed && (Age(x) >= skills[index].Duration || (air && !skills[index].InAir))))
                    Stop(x);
            }
            if (_state[x] == 0)
            {
                if (!pressed || character >= 12) return false;
                for (int i = 0; i < skills.Count; i++)
                {
                    CustomSkill skill = skills[i];
                    if (skill.InAir != air || (skill.Characters & (1 << (character % 6))) == 0 || skill.WithBall != HasBall(ram, x) ||
                        skill.Buttons != (held & 0xC0) || skill.Direction != Relative(held & 15, ram[0x4A3 + x])) continue;
                    Start(ram, x, i);
                    break;
                }
            }
            if (_state[x] == 0) return false;
            ram[0x479 + x] = 0xFF;
            ram[0x4B0 + x] = rom.ReadByte(Angles.Offset(held & 15));
            ClassicPadGestures.Consume(ram, pad, rom);
            return true;
        }

        public SkillPhase? Frame(TeamRecord[]? teams, int x)
        {
            if ((uint)x >= Objects) return null;
            int index = _state[x] - 1;
            if (index < 0 || teams == null || index >= teams[x & 1].CustomSkills.Count) return null;
            return teams[x & 1].CustomSkills[index].At(Age(x) - 1);
        }

        private CustomSkill? Current(ReadOnlySpan<byte> ram, int x, TeamRecord[] teams)
        {
            int index = _state[x] - 1;
            if (index < 0) return null;
            var skills = teams[x & 1].CustomSkills;
            if (index >= skills.Count || (_state[Objects + x] & Character) != ram[0x532 + x] || !CanAct(ram, x)
                || skills[index].WithBall != HasBall(ram, x) || (skills[index].InAir && !Jumping(ram, x)))
            {
                Stop(x);
                return null;
            }
            return skills[index];
        }

        public int PhaseStep(TeamRecord[]? teams, int x)
        {
            if ((uint)x >= Objects || teams == null) return 0;
            int index = _state[x] - 1;
            var skills = teams[x & 1].CustomSkills;
            if (index < 0 || index >= skills.Count) return 0;
            skills[index].At(Age(x) - 1, out int phaseStep);
            return phaseStep < 0 ? 0 : phaseStep;
        }

        internal bool Protected(int x) => (_protected & (1 << x)) != 0;

        private static bool Challenge(int order) =>
            order == 0x19 || order == 0x22 || order == 0x23 || order == 0x3B || order == 0x42;

        // The AI still chooses when to challenge, jump or start running. Substitute the first
        // matching opted-in skill for that decision. An aerial move can start just after takeoff.
        private bool TryBot(ReadOnlySpan<byte> ram, int x, TeamRecord team, bool takeoff)
        {
            int character = ram[0x532 + x], order = ram[0x479 + x];
            if (_state[x] != 0 || ram[0x650 + x] < 128 || character >= 12 || !CanAct(ram, x)) return false;
            bool challenge = Challenge(order);
            bool run = order == 0x21 && (ram[0x459 + x] & 127) != 0x21;
            if (!takeoff && !challenge && !run && order != 0x30) return false;
            for (int i = 0; i < team.CustomSkills.Count; i++)
            {
                var s = team.CustomSkills[i];
                if (!s.AllowBots || s.InAir != Jumping(ram, x) || s.WithBall != HasBall(ram, x) ||
                    (s.Characters & (1 << (character % 6))) == 0) continue;
                bool matches = takeoff ? !s.Attacks : s.Attacks ? challenge : s.Jumps ? order == 0x30 : run;
                if (!matches) continue;
                Start(ram, x, i);
                return true;
            }
            return false;
        }

        internal void BeforeContacts(Span<byte> ram, TeamRecord[] teams)
        {
            _protected = _wasJumping = 0;
            for (int x = 0; x < Objects; x++)
            {
                var team = teams[x & 1];
                if (team.CustomSkills.Count == 0) continue;
                if (Jumping(ram, x)) _wasJumping |= 1 << x;
                if (_state[x] == 0 && !TryBot(ram, x, team, false)) continue;
                var skill = Current(ram, x, teams);
                var phase = skill?.At(Age(x));
                if (phase == null) continue;
                // Ignore repeated CPU movement orders while the skill owns locomotion.
                // Leave forced actions, knockdowns and ball commands to ApplyPending.
                int order = ram[0x479 + x];
                if (ram[0x650 + x] >= 128 && skill!.AllowBots &&
                    (Challenge(order) || order == 0x30 || order == 1 || order == 0x20 || order == 0x21 || order == 0x0F))
                    ram[0x479 + x] = 0xFF;
                // Guard the same phase against earlier and later opponents in the object loop.
                if (phase.Protected) _protected |= 1 << x;
            }
        }

        internal void Attack(Span<byte> ram, int x, TeamRecord[] teams, ClassicPrgRom rom)
        {
            if ((uint)x >= Objects || _state[x] == 0 || (_state[Objects + x] & Hit) != 0) return;
            var phase = Frame(teams, x);
            if (phase == null || phase.Attack == SkillAttack.None) return;
            int movement = ram[0x459 + x] & 127;
            if (movement != 0x20 && (phase.Attack == SkillAttack.Slide ||
                (movement != 0x30 && movement != 0x57 && movement != 0x52))) return;
            if (ClassicPlayerContact.Collide(ram, x, rom, phase)) _state[Objects + x] |= Hit;
        }

        // An attacker with a higher object number runs after the target. Honour the result of
        // 9D65 and B217 before the snapshot and picture, without resolving the same contact again.
        internal void AfterContacts(ReadOnlySpan<byte> ram, TeamRecord[] teams)
        {
            for (int x = 0; x < Objects; x++)
            {
                if (_state[x] != 0) Current(ram, x, teams);
                else if ((_wasJumping & (1 << x)) == 0 && teams[x & 1].CustomSkills.Count > 0 && Jumping(ram, x))
                    TryBot(ram, x, teams[x & 1], true);
            }
            _protected = _wasJumping = 0;
        }

        // Called after ApplyPending. Return true to dispatch the common 8750 flight tail.
        internal bool Advance(Span<byte> ram, int x, TeamRecord[] teams, ClassicPrgRom rom)
        {
            if ((uint)x >= Objects) return false;
            var skill = Current(ram, x, teams);
            if (skill == null) return false;
            int age = Age(x);
            var phase = skill.At(age, out int phaseStep);
            bool air = Jumping(ram, x);
            if (phase == null)
            {
                Stop(x);
                if (!air) ram[0x459 + x] = skill.RunOut ? (byte)0x21 : (byte)1;
                return false;
            }
            _state[2 * Objects + x] = (byte)(age + 1);
            _state[3 * Objects + x] = (byte)((age + 1) >> 8);
            if (phaseStep == 0)
            {
                _state[Objects + x] &= 0xBF;
                if (phase.Sound != SkillSound.None)
                {
                    byte sound = phase.Sound switch
                    {
                        SkillSound.Jump => 0x2B, SkillSound.Swing => 0x3B,
                        SkillSound.Hit => 0x36, SkillSound.HeavyHit => 0x37,
                        _ => throw new InvalidOperationException()
                    };
                    ClassicSoundEffects.Request(ram, sound, rom);
                }
            }
            if (!air && phaseStep == 0 && phase.Jump != SkillJump.None)
            {
                // 8721 / 87DF launch once. The movement remains the original collision table key.
                ClassicActionTransition.InitializeMovement(ram, x, phase.Jump == SkillJump.High ? (byte)0x57 : (byte)0x30);
                if (phase.Sound == SkillSound.None) ClassicSoundEffects.Request(ram, 0x2B, rom);
                Launch(ram, x, phase.Jump, rom);
                air = true;
            }
            if (!air)
            {
                if ((ram[0x459 + x] & 127) != 0x20) ram[0x459 + x] = 0x20;
                return false;
            }
            if ((ram[0x459 + x] & 127) == 0x30)
                ClassicPlayerAnimation.SelectSubtype(ram, x, 0, 0, rom);
            Velocity(ram, x, phase, rom);
            return true;
        }

        public static void Launch(Span<byte> ram, int x, SkillJump jump, ClassicPrgRom rom)
        {
            if (jump == SkillJump.None) return;
            ClassicVerticalMotion.Launch(ram, x, jump == SkillJump.High ? (byte)10 : (byte)0, rom);
        }

        internal void Velocity(Span<byte> ram, int x, SkillPhase phase, ClassicPrgRom rom)
        {
            ApplyVelocity(ram, x, phase.Direction, phase.Speed, _state[Objects + x], rom);
        }

        public static void ApplyVelocity(Span<byte> ram, int x, int dir, int speed, int facing, ClassicPrgRom rom)
        {
            if (!CustomSkill.ValidDirection(dir) || (uint)speed > 15 || (uint)x >= Objects) throw new ArgumentOutOfRangeException();
            int direction = Relative(dir, facing);
            ram[0x496 + x] = rom.ReadByte(Angles.Offset(direction));
            ClassicPlanarMotion.SetProfileVelocity(ram, x, direction == 0 ? (byte)0 : (byte)speed, rom);
        }
    }
}
