using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>One cursor per field object. Inputs go through the standard pad window, including remote humans.</summary>
    public sealed class CustomSkillState
    {
        private const int Objects = 12;
        public const int Size = 4 * Objects;
        private readonly byte[] _state = new byte[Size];
        private static readonly ClassicRomAddress Angles = ClassicRomAddress.Source(4, 0xB727);

        public bool Active
        {
            get
            {
                for (int x = 0; x < Objects; x++) if (_state[x] != 0) return true;
                return false;
            }
        }

        public void Clear() => Array.Clear(_state, 0, Size);
        internal void Save(Span<byte> dest) => _state.AsSpan().CopyTo(dest);
        internal void Load(ReadOnlySpan<byte> src)
        {
            if (src.Length != Size) throw new ArgumentException("Invalid skill cursor size.");
            for (int x = 0; x < Objects; x++)
            {
                int id = src[x], character = src[Objects + x], age = src[2 * Objects + x] | src[3 * Objects + x] << 8;
                if (id > CustomSkill.MaxSkills || (character & 127) >= 12 || age > SkillPhase.MaxSteps * CustomSkill.MaxPhases ||
                    (id == 0 && (character | age) != 0))
                    throw new ArgumentException("Invalid skill cursor.");
            }
            src.CopyTo(_state);
        }

        private int Age(int x) => _state[2 * Objects + x] | _state[3 * Objects + x] << 8;
        private void Stop(int x) => _state[x] = _state[Objects + x] = _state[2 * Objects + x] = _state[3 * Objects + x] = 0;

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
                if (index >= skills.Count || (_state[Objects + x] & 127) != character ||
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
                    _state[x] = (byte)(i + 1);
                    _state[Objects + x] = (byte)(character | (ram[0x4A3 + x] & 128));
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
            if (index >= skills.Count || (_state[Objects + x] & 127) != ram[0x532 + x] || !CanAct(ram, x)
                || skills[index].WithBall != HasBall(ram, x) || (skills[index].InAir && !Jumping(ram, x)))
            {
                Stop(x);
                return null;
            }
            return skills[index];
        }

        // An attacker with a higher object number runs after the target. Honour the result of
        // 9D65 and B217 before the snapshot and picture, without resolving the same contact again.
        internal void AfterContacts(ReadOnlySpan<byte> ram, TeamRecord[] teams)
        {
            for (int x = 0; x < Objects; x++)
                if (_state[x] != 0) Current(ram, x, teams);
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
            if (!air && phaseStep == 0 && phase.Jump != SkillJump.None)
            {
                // 8721 / 87DF launch once. The movement remains the original collision table key.
                ClassicActionTransition.InitializeMovement(ram, x, phase.Jump == SkillJump.High ? (byte)0x57 : (byte)0x30);
                ClassicSoundEffects.Request(ram, 0x2B, rom);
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
