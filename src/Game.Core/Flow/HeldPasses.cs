using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E17.a: passes by the length of the press, for the humans of the new modes (developer, 2026-12-02; tasks/E17-controls/a-pass-by-hold).
    /// The original kicks a pass on the press of A (pad router 04:B4C9, rules 4-6 give action $0A to the player with the ball). Here
    /// the press only starts a count; the pass is kicked on the release, with the direction held then:
    /// <list type="bullet">
    /// <item>released before <see cref="Medium"/> frames: short, on the ground (profile $10) to the teammate in the direction, else the
    /// original's short offset (06:A41B);</item>
    /// <item>released before <see cref="Strong"/> frames: medium, always lofted, to the teammate, else twice the offset;</item>
    /// <item>later: strong and high (the profile <see cref="HighSteps"/> steps slower than the distance's, so the ball hangs longer),
    /// to the teammate, else <see cref="StrongReach"/> times the offset (developer: "as far as an ordinary kick"; the factor is this
    /// task's estimate).</item>
    /// </list>
    /// After a human's pass the held direction of the passer bends the ball as 06:96DA bends an ordinary shot (curl), while the ball is
    /// in the pass movements $04, $06 or $07 and nobody else has touched it. The computer's passes stay the original's.
    /// <para>State of the match outside the 2 KiB RAM (<see cref="ClassicStepState.Passes"/>): it goes into the match's snapshot as
    /// <see cref="Size"/> bytes (<see cref="Save"/>).</para>
    /// </summary>
    public sealed class HeldPasses
    {
        /// <summary>Frames (60 a second) from which a press is a medium and a strong pass (developer: 1 s and 2 s).</summary>
        public const int Medium = 60, Strong = 120;

        /// <summary>The strong pass's profile is this many steps (of 2) below the distance's.</summary>
        public const int HighSteps = 2;

        /// <summary>A strong pass without a teammate flies this many times the original's short offset.</summary>
        public const int StrongReach = 3;

        /// <summary>Bytes of <see cref="Save"/>: per pad the object (FF none) and the frames, the pending kick's object (FF none) and
        /// class, the curler (FF none).</summary>
        public const int Size = 11;

        private const byte PassAction = 0x0A, ButtonA = 0x80, None = 0xFF;
        private readonly int[] _object = { -1, -1, -1, -1 };
        private readonly int[] _frames = new int[4];
        private int _pendingObject = -1, _pendingClass;

        /// <summary>The object whose pass the ball is flying with and who may curl it; -1: none.</summary>
        public int Curler { get; private set; } = -1;

        /// <summary>Something is held, pending or curling (the snapshot hash takes the bytes then).</summary>
        public bool Active => Curler >= 0 || _pendingObject >= 0 || _object[0] >= 0 || _object[1] >= 0 || _object[2] >= 0 || _object[3] >= 0;

        public void Save(Span<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            for (int pad = 0; pad < 4; pad++)
            {
                bytes[2 * pad] = _object[pad] < 0 ? None : (byte)_object[pad];
                bytes[2 * pad + 1] = _object[pad] < 0 ? (byte)0 : (byte)_frames[pad];
            }

            bytes[8] = _pendingObject < 0 ? None : (byte)_pendingObject;
            bytes[9] = _pendingObject < 0 ? (byte)0 : (byte)_pendingClass;
            bytes[10] = Curler < 0 ? None : (byte)Curler;
        }

        /// <summary>Reads <see cref="Save"/>'s bytes; throws <see cref="ArgumentException"/> for bytes it cannot produce.</summary>
        public void Load(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            for (int pad = 0; pad < 4; pad++)
                if (!Valid(bytes[2 * pad], 12) || bytes[2 * pad] == None && bytes[2 * pad + 1] != 0) throw new ArgumentException("Unknown held pass.", nameof(bytes));
            if (!Valid(bytes[8], 12) || bytes[8] == None && bytes[9] != 0 || bytes[9] > 2 || !Valid(bytes[10], 12))
                throw new ArgumentException("Unknown held pass.", nameof(bytes));
            for (int pad = 0; pad < 4; pad++)
            {
                _object[pad] = bytes[2 * pad] == None ? -1 : bytes[2 * pad];
                _frames[pad] = bytes[2 * pad + 1];
            }

            _pendingObject = bytes[8] == None ? -1 : bytes[8];
            _pendingClass = bytes[9];
            Curler = bytes[10] == None ? -1 : bytes[10];
        }

        /// <summary>Nothing held, pending or curling.</summary>
        public void Clear() => Load(Empty);

        private static readonly byte[] Empty = { None, 0, None, 0, None, 0, None, 0, None, 0, None };

        private static bool Valid(byte obj, int count) => obj == None || obj < count;

        /// <summary>The press class of a pass: 0 short, 1 medium, 2 strong.</summary>
        public static int ClassOf(int frames) => frames >= Strong ? 2 : frames >= Medium ? 1 : 0;

        /// <summary>The pad of <paramref name="pad"/> holds a pass for <paramref name="obj"/>, frames so far; -1: none.</summary>
        public int Holding(int pad, int obj) => _object[pad] == obj ? _frames[pad] : -1;

        /// <summary>
        /// The pad router (04:B4C9) of a human pad, with its chosen action (null: none). Returns the action to store: a pass press is
        /// held back, the release of a held one gives the pass ($0A) with the angle of the held direction (04:B727 by $1D).
        /// </summary>
        internal int? Route(Span<byte> ram, ClassicPrgRom rom, int pad, int obj, int? action)
        {
            bool owner = ram[0x4D6] == obj;
            if (_object[pad] >= 0 && (_object[pad] != obj || !owner)) _object[pad] = -1;    // lost the ball or another player
            if (_object[pad] >= 0)
            {
                if ((ram[0x04 + pad] & ButtonA) != 0)
                {
                    if (_frames[pad] < 255) _frames[pad]++;
                    return action == PassAction ? null : action;
                }

                _pendingObject = obj;
                _pendingClass = ClassOf(_frames[pad]);
                _object[pad] = -1;
                ram[0x4B0 + obj] = rom.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xB727 + (ram[0x1D] & 0x0F))));
                return PassAction;
            }

            if (action != PassAction || !owner) return action;
            _object[pad] = obj;
            _frames[pad] = 0;
            return null;
        }

        /// <summary>The press class of the pass <paramref name="owner"/> is kicking now (06:A2FA), taken once; -1: not a held pass.</summary>
        internal int TakeClass(int owner)
        {
            if (_pendingObject != owner) return -1;
            _pendingObject = -1;
            Curler = owner;
            return _pendingClass;
        }

        /// <summary>Before the ball's handler (06:8C9D), every step: a held press whose player no longer has the ball is dropped (the pad
        /// router does not run for a player who is down), and a human's pass bends while it flies.</summary>
        internal void Curl(Span<byte> ram, int ball, ClassicPrgRom rom)
        {
            for (int pad = 0; pad < _object.Length; pad++)
                if (_object[pad] >= 0 && ram[0x4D6] != _object[pad]) _object[pad] = -1;
            if (Curler < 0) return;
            int movement = ram[0x459 + ball] & 0x7F;
            if ((movement != 4 && movement != 6 && movement != 7) || ram[0x4D6] != Curler) { Curler = -1; return; }
            if ((ram[0x459 + ball] & 0x80) == 0) return;                         // the kick's first step sets the speed
            ClassicShot.SteerBy(ram, ball, Curler, rom);
        }

        /// <summary>The pass profile of a held pass (after 06:A47D chose the original's): <paramref name="pressClass"/> 0 flat, 1 lofted,
        /// 2 lofted <see cref="HighSteps"/> steps slower.</summary>
        public static void Profile(Span<byte> ram, ClassicPrgRom rom, int pressClass)
        {
            int index;
            if (pressClass == 0) index = 0x10;
            else
            {
                int sum = (ram[0x34] + ram[0x36]) & 0xFF;                        // the distance's index as A47D before its flat rule
                index = (sum < 14 ? sum : 14) & 14;
                if (pressClass == 1 && index < 4) index = 4;
                if (pressClass == 2) index = index > 2 * HighSteps ? index - 2 * HighSteps : 0;
            }

            ram[0x2B] = (byte)index;
            ram[0x2C] = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xA4C6 + index)));
            ram[0x2D] = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xA4C7 + index)));
        }

        /// <summary>How many times the original's offset a held pass without a teammate flies.</summary>
        internal static int Reach(int pressClass) => pressClass == 2 ? StrongReach : pressClass + 1;
    }
}
