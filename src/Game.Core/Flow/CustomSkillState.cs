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

        private static bool Ground(ReadOnlySpan<byte> ram, int x)
        {
            int m = ram[0x459 + x] & 127;
            return ram[0x58] == 0 && ram[0x59] == 2 && (ram[0x57] & 0x20) == 0 && ram[0x5C] == 0
                && (ram[0x486 + x] & 0xB0) == 0 && (m == 1 || m == 0x20 || m == 0x21 || m == 0x0F);
        }

        private static bool HasBall(ReadOnlySpan<byte> ram, int x) =>
            (ram[0x492] & 0x40) != 0 && ram[0x4D6] == x;

        private static int Relative(int direction, int facing) =>
            (facing & 128) != 0 && (direction & 3) != 0 ? direction ^ 3 : direction;

        // Only a new button edge with the exact combination claims a normal action.
        internal bool Route(Span<byte> ram, int pad, int x, TeamRecord[] teams, ClassicPrgRom rom)
        {
            var skills = teams[x & 1].CustomSkills;
            if (skills.Count == 0 || !Ground(ram, x)) return false;
            int queued = ram[0x479 + x];
            if (queued < 128 && queued != 1 && queued != 0x20 && queued != 0x21) return false;
            int held = ram[4 + pad], character = ram[0x532 + x];
            bool pressed = (ram[8 + pad] & 0xC0) != 0;
            if (_state[x] != 0)
            {
                int index = _state[x] - 1;
                if (index >= skills.Count || (_state[Objects + x] & 127) != character ||
                    skills[index].WithBall != HasBall(ram, x) || (pressed && Age(x) >= skills[index].Duration))
                    Stop(x);
            }
            if (_state[x] == 0)
            {
                if (!pressed || character >= 12) return false;
                for (int i = 0; i < skills.Count; i++)
                {
                    CustomSkill skill = skills[i];
                    if ((skill.Characters & (1 << (character % 6))) == 0 || skill.WithBall != HasBall(ram, x) ||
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

        // Called after ApplyPending. A collision, a new owner or a substitution cancels the move.
        internal void Advance(Span<byte> ram, int x, TeamRecord[] teams)
        {
            if ((uint)x >= Objects) return;
            int index = _state[x] - 1;
            if (index < 0) return;
            var skills = teams[x & 1].CustomSkills;
            int who = _state[Objects + x];
            if (index >= skills.Count || (who & 127) != ram[0x532 + x] || !Ground(ram, x)
                || skills[index].WithBall != HasBall(ram, x))
            {
                Stop(x);
                return;
            }
            var skill = skills[index];
            int age = Age(x);
            var phase = skill.At(age);
            if (phase == null)
            {
                Stop(x);
                ram[0x459 + x] = skill.RunOut ? (byte)0x21 : (byte)1;
                return;
            }
            if ((ram[0x459 + x] & 127) != 0x20) ram[0x459 + x] = 0x20;
            _state[2 * Objects + x] = (byte)(age + 1);
            _state[3 * Objects + x] = (byte)((age + 1) >> 8);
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
