using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E17.c: the passes of the T358 hack in the new modes (developer, 2026-12-03: "пока сделаем точно как в Т358"; research note
    /// research/notes/T358-PASSES.md). Addresses are the hack's (8 KiB bank:CPU address); its RAM is kept here, outside the 2 KiB RAM,
    /// and goes into the match's snapshot as <see cref="Size"/> bytes (<see cref="Save"/>).
    /// <list type="bullet">
    /// <item>The pass is kicked on the press, as in the original; the press length does not change it.</item>
    /// <item>Direction (0D:A2FA): a human passer's direction is ignored for 4 frames after the field states $44/$48 (0D:BEF0, `$7BBE`),
    /// and the stored command is used as is while `$072C` runs (5 frames after a field state with `$5C` &amp; $0C: the set pieces).</item>
    /// <item>Height and speed (<see cref="Profile"/>, 16:9D92, for every pass): a near teammate on the ground pass, a far one lofted, by
    /// the hack's tables; no teammate or set pieces: the original's table.</item>
    /// <item>Lead (16:8B05): to a near teammate the ball's speed high bytes get the teammate's own (clamped).</item>
    /// <item>The held-pass shot (16:8937): A still held at the kick (press counter `$7BB0` &gt;= 3) and a direction held, in open play:
    /// the ball becomes a shot (movement $85) with a preset speed for the direction, which the held direction curls (16:8400) and
    /// which keeps flying as a shot while `$078F` runs (3D:7006).</item>
    /// </list>
    /// The hack's own control (one player a pad, Select to the keeper, passes to the captain going to the controlled player) is not
    /// taken: the remake keeps its own.
    /// </summary>
    public sealed class T358Passes
    {
        /// <summary>Bytes of <see cref="Save"/>: press counters of pads 0-3 (`$7BB0`), `$072B`, `$072C`, `$7BBE` of sides 0 and 1,
        /// `$078F`, `$0794`, `$7BCD`.</summary>
        public const int Size = 11;

        /// <summary>The held-pass shot needs the pad's press counter at least this. The hack asks 3 (16:8974), but its ball leaves 14-22
        /// frames after the press, so 3 means "A still down at the kick"; the remake's (the original's) leaves about 8 frames after it,
        /// when the counter is 1 or 2, so 1 keeps that meaning.</summary>
        public const int ShotPresses = 1;

        private const int Ball = ClassicFieldState.BallIndex, None = 0xFF;
        private readonly byte[] _presses = new byte[4];
        private readonly byte[] _guard = new byte[2];
        private byte _restart, _setPiece;
        // E42.ac: high nibble of the set-piece timer byte. Zero keeps old snapshots valid.
        internal byte RestartCall { get; set; }
        private int _distance;

        /// <summary>`$078F`: frames the held-pass shot keeps flying as a shot (0: no such shot).</summary>
        public byte Float { get; private set; }

        /// <summary>`$0794`: the held-pass shot's preset byte (its curl rule).</summary>
        public byte Spin { get; private set; }

        /// <summary>`$7BCD`: the teammate the last pass searched for (0D:A385), $FF none.</summary>
        public byte Target { get; private set; } = None;

        /// <summary>A pad's press counter (`$7BB0` low nibble); a match with <see cref="HumanControl"/> keeps them per human (E6.c).</summary>
        public int Presses(int pad) => _presses[pad];

        /// <summary>The set-piece timer `$072C` runs.</summary>
        public bool SetPiece => _setPiece != 0;

        /// <summary>Anything differs from <see cref="Clear"/> (the snapshot hash takes the bytes then).</summary>
        public bool Active
        {
            get
            {
                Span<byte> bytes = stackalloc byte[Size];
                Save(bytes);
                return !bytes.SequenceEqual(Empty);
            }
        }

        public void Save(Span<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            _presses.CopyTo(bytes);
            bytes[4] = _restart;
            bytes[5] = (byte)(_setPiece | RestartCall << 4);
            bytes[6] = _guard[0];
            bytes[7] = _guard[1];
            bytes[8] = Float;
            bytes[9] = Spin;
            bytes[10] = Target;
        }

        /// <summary>Reads <see cref="Save"/>'s bytes; throws <see cref="ArgumentException"/> for bytes it cannot produce.</summary>
        public void Load(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            for (int pad = 0; pad < 4; pad++)
                if (bytes[pad] > 0x0F) throw new ArgumentException("Unknown press counter.", nameof(bytes));
            if (bytes[4] > 5 || (bytes[5] & 15) > 5 || (bytes[5] >> 4) > RestartCalls.Waiting ||
                bytes[6] > 4 || bytes[7] > 4 || bytes[10] != None && bytes[10] >= 12)
                throw new ArgumentException("Unknown pass state.", nameof(bytes));
            bytes.Slice(0, 4).CopyTo(_presses);
            _restart = bytes[4];
            _setPiece = (byte)(bytes[5] & 15);
            RestartCall = (byte)(bytes[5] >> 4);
            _guard[0] = bytes[6];
            _guard[1] = bytes[7];
            Float = bytes[8];
            Spin = bytes[9];
            Target = bytes[10];
        }

        /// <summary>The state of a match that has not passed yet.</summary>
        public void Clear() => Load(Empty);

        private static readonly byte[] Empty = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, None };

        /// <summary>
        /// Once a field frame, before the objects (06:BD6A); not while paused. The timers of 12:86B0 (`$072B` 5 frames after field
        /// state $48, `$072C` 5 frames after a state with $5C &amp; $0C), `$7BBE` (12:85C8: 4 for the owner's side in states $44/$48)
        /// and the press counters (12:969D: +1 while A is held, at most $0F, not on the frame of a new press, 0 when A is up).
        /// </summary>
        internal void Tick(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            byte state = cpu.MatchFlags;
            if (state == 0x48) _restart = 5;
            if ((state & 0x0C) != 0) _setPiece = 5;
            if (state == 0x44 || state == 0x48) _guard[new ClassicFieldState(ram).LastOwner & 1] = 4;
            if (state >= 0x80) return;
            if (_restart != 0) _restart--;
            if (_setPiece != 0) _setPiece--;
            for (int side = 0; side < 2; side++)
                if (_guard[side] != 0) _guard[side]--;
            if ((cpu.Frame & 3) != 0) return;                                   // the counter's pace: one in 4 frames
            if (ClassicStepState.Current?.Humans is { } humans)
            {
                // E6.c: a counter per human (HumanControl record byte 9), by the same rule.
                for (int h = 1; h <= HumanControl.Humans; h++)
                {
                    Span<byte> record = humans.Record(h);
                    if (record[1] != 0) continue;
                    if ((record[0] & 0x80) == 0) record[HumanControl.RecordSize - 1] = 0;
                    else if (record[HumanControl.RecordSize - 1] < 0x0F) record[HumanControl.RecordSize - 1]++;
                }

                return;
            }

            var pads = new ClassicPadWindow(ram);
            for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++)
            {
                if (pads.Presses[pad] != 0) continue;
                if ((pads.Holds[pad] & 0x80) == 0) _presses[pad] = 0;
                else if (_presses[pad] < 0x0F) _presses[pad]++;
            }
        }

        /// <summary>0D:BEF0: the passer counts as a human (`$0650` bit 7 clear) unless its side's `$7BBE` runs.</summary>
        internal bool Human(ReadOnlySpan<byte> ram, int owner) =>
            !ClassicPadWindow.IsCpuAtOwnerOffset(ram, (byte)owner) && _guard[owner & 1] == 0;

        /// <summary>0D:A385: the result of the teammate search.</summary>
        internal void Searched(int target) => Target = (byte)target;

        /// <summary>16:9D92 in place of the original's 06:A47D: the profile ($2B) and the speed multiplier ($2C/$2D).</summary>
        internal void Profile(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.ScratchWord(0x34).Write((cpu.Scratch[0x38] | cpu.Scratch[0x39] << 8) >> 4);
            cpu.ScratchWord(0x36).Write((cpu.Scratch[0x3A] | cpu.Scratch[0x3B] << 8) >> 4);
            int sum = (cpu.Scratch[0x34] + cpu.Scratch[0x36]) & 0xFF;
            int z = (sum < 0x12 ? sum : 0x12) & 0x1E;
            int y = (z < 0x0E ? z : 0x0E) & 0x0E;
            _distance = z;
            var field = new ClassicFieldState(ram);
            int height = field.Object(x).HeightLow;
            bool ground = height == 0 || height >= 0x80;
            if (cpu.Mode == 0x22 || cpu.Mode == 0x62) { Original(ram, rom, y); return; }
            if (_setPiece != 0)
            {
                Original(ram, rom, y < 5 && ground ? 0x10 : y);
                return;
            }

            if (Target == None) { Original(ram, rom, y); return; }
            if (z < 7 && field.Ball.StateFlags < 0x80 && ground)
            {
                cpu.Scratch[0x2B] = 0x10;
                Multiplier(ram, Ground[z >> 1]);
                return;
            }

            cpu.Scratch[0x2B] = (byte)y;
            Multiplier(ram, Lofted[z >> 1]);
        }

        /// <summary>
        /// 16:8937, after the pass setup (0C:8EB9) of every pass: the lead (16:8B05), then the held-pass shot. The ball's movement is
        /// `$0465` = $84 (the pass's first frame).
        /// </summary>
        internal void AfterSetup(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            Lead(ram);
            Float = 0;
            if (cpu.MatchFlags != 0 || _restart != 0 || RestartCall != 0) return;     // no held-A conversion on a restart
            var field = new ClassicFieldState(ram);
            if (field.Ball.Movement != 0x84) return;
            byte owner = field.LastOwner;
            int presses, hold;
            if (ClassicStepState.Current?.Humans is { } humans)
            {
                // E6.c: the owner's human, its counter and its hold.
                int human = owner <= HumanControl.LastObject ? humans.HumanOf(owner) : 0;
                if (human == 0) return;
                presses = humans.Record(human)[HumanControl.RecordSize - 1];
                hold = humans.Record(human)[0];
            }
            else
            {
                int pad = ClassicPadWindow.FirstSlot(ram, owner);
                if (pad < 0) return;
                presses = _presses[pad];
                hold = new ClassicPadWindow(ram).Holds[pad];
            }

            int direction = hold & 0x0F;
            if (ClassicStepState.CurrentSkills?.IsStandPass(owner) == true)
            {
                // E32.j: read A at contact. The four-step counter can miss a release during the short hop.
                // With no aim use the same facing fallback as ClassicPassSetup.
                if ((hold & 0x80) == 0) return;
                if (direction == 0) direction = field.LastOwnerSlot.Facing >= 0x80 ? 2 : 1;
            }
            else if (presses < ShotPresses) return;
            int preset = (field.LastOwnerSlot.NewAngle >= 0x80 ? DownOrLeft : UpOrRight)[direction];
            if (preset >= 0x80) return;
            int at = (preset >> 3) * 7;
            var ball = ram.Slice(Ball);
            FieldWord.VelocityX.WriteHighFirst(ball, Presets[at], Presets[at + 1]);
            FieldWord.VelocityY.WriteHighFirst(ball, Presets[at + 2], Presets[at + 3]);
            FieldWord.VelocityZ.WriteHighFirst(ball, Presets[at + 4], Presets[at + 5]);
            Spin = Presets[at + 6];
            cpu.Slot(Ball).GravityLow = 0x80;
            new ClassicFieldEditor(ram).SetMovement(Ball, 0x85);
            Float = 0x10;
        }

        /// <summary>0C:6B52: the pass goes the ground pass's way ($2B = $10) unless it became the held-pass shot.</summary>
        internal bool Flat(Span<byte> ram) => ClassicImage.From(ram).Scratch[0x2B] == 0x10 && Float == 0;

        /// <summary>06:9856 (the ball's power reset), as the hack's 3D:6439: no held-pass shot any more.</summary>
        internal void Reset() => Float = 0;

        /// <summary>
        /// 06:96DA for the ball while the held-pass shot flies (3D:6B2F: no shot timer `$04C9`, `$078F` running): 16:8400 instead of
        /// the original's curl. The caller has checked 96DA's own gates (no super subtype, a human owner, a held direction).
        /// </summary>
        internal bool Curls(Span<byte> ram, int x) => x == Ball && ClassicImage.From(ram).Ball.ActionTimer == 0 && Float != 0;

        /// <summary>16:8400 (angles: Up $00, Right $40, Down $80, Left $C0): Up or Down bends a sideways or diagonal shot (Y speed by
        /// $50, a diagonal's by $30 with its X speed), Right or Left an upward or downward one (`$0794` bit 7: X speed by $50).</summary>
        internal void Curl(Span<byte> ram, int owner)
        {
            int angle = new ClassicFieldState(ram).OwnerSlot((byte)owner).NewAngle;
            if (angle == 0x00 || angle == 0x80)
            {
                if (Spin >= 0x80) return;
                if (Spin == 0x1F || Spin == 0x2D)
                {
                    Vertical(ram, angle, 0x30);
                    if (angle == 0) Faster(ram, FieldWord.VelocityX, 0x30); else Slower(ram, FieldWord.VelocityX, 0x30);
                }
                else if (Spin == 0x0F || Spin == 0x3D)
                {
                    Vertical(ram, angle, 0x30);
                    if (angle != 0) Faster(ram, FieldWord.VelocityX, 0x30); else Slower(ram, FieldWord.VelocityX, 0x30);
                }
                else Vertical(ram, angle, 0x50);
            }
            else if (angle == 0x40 || angle == 0xC0)
            {
                if (Spin < 0x80) return;
                if (angle == 0x40) Faster(ram, FieldWord.VelocityX, 0x50); else Slower(ram, FieldWord.VelocityX, 0x50);
            }
        }

        /// <summary>
        /// 3D:7000 in the shot's handler (0C:8F2D) when `$04C9` is 0: true keeps the ball a shot this frame (no fall into movement $06).
        /// It counts `$078F` down (twice on a wet ball, `$050D` bit 7) while the shot flies in open play above the ground.
        /// </summary>
        internal bool KeepsShot(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (Float == 0) return false;
            var ball = new ClassicFieldState(ram).Ball;
            int height = ball.HeightLow;
            if (cpu.MatchFlags != 0 || ball.Movement != 0x85 || height == 0 || height >= 0x80)
            {
                Float = 0;
                return false;
            }

            Float--;
            if (cpu.WetTimer >= 0x80) Float--;
            return true;
        }

        // 16:8B05: a near teammate's speed high bytes, X clamped to -3..2 and Y to -2..2, are added to the ball's.
        private void Lead(Span<byte> ram)
        {
            if (_setPiece != 0 || Target == None || _distance >= 7) return;
            var target = ram.Slice(Target);
            int vx = FieldWord.VelocityX.ReadHigh(target), vy = FieldWord.VelocityY.ReadHigh(target);
            vx = vx < 0x80 ? (vx > 2 ? 2 : vx) : (vx < 0xFD ? 0xFD : vx);
            vy = vy < 0x80 ? (vy > 2 ? 2 : vy) : (vy < 0xFE ? 0xFE : vy);
            var ball = ram.Slice(Ball);
            FieldWord.VelocityX.WriteHigh(ball, FieldWord.VelocityX.ReadHigh(ball) + vx);
            FieldWord.VelocityY.WriteHigh(ball, FieldWord.VelocityY.ReadHigh(ball) + vy);
        }

        // 16:84B0: Down (angle $80) adds to the Y speed up to +5, Up ($00) subtracts down to -4.
        private static void Vertical(Span<byte> ram, int angle, int step)
        {
            if (angle != 0) Faster(ram, FieldWord.VelocityY, step);
            else Slower(ram, FieldWord.VelocityY, step);
        }

        // 16:84FD / 84BE: + step unless the high byte is already 5 or more.
        private static void Faster(Span<byte> ram, FieldWord velocity, int step)
        {
            var ball = ram.Slice(Ball);
            int hi = velocity.ReadHigh(ball);
            if (hi < 0x80 && hi >= 5) return;
            velocity.Write(ball, (velocity.ReadLow(ball) | hi << 8) + step);
        }

        // 16:8519 / 84DA: - step unless the high byte is already below -4.
        private static void Slower(Span<byte> ram, FieldWord velocity, int step)
        {
            var ball = ram.Slice(Ball);
            int hi = velocity.ReadHigh(ball);
            if (hi >= 0x80 && hi < 0xFC) return;
            velocity.Write(ball, (velocity.ReadLow(ball) | hi << 8) - step);
        }

        private static void Original(Span<byte> ram, ClassicPrgRom rom, int index)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x2B] = (byte)index;
            cpu.Scratch[0x2C] = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xA4C6 + index)));
            cpu.Scratch[0x2D] = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(0xA4C7 + index)));
        }

        private static void Multiplier(Span<byte> ram, int value)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x2C] = (byte)value;
            cpu.Scratch[0x2D] = (byte)(value >> 8);
        }


        // 16:9E45 (lofted, by the distance index Z / 2) and 16:9E85 (ground, Z < 7).
        private static readonly int[] Lofted = { 0x300, 0x300, 0x400, 0x400, 0x500, 0x500, 0x600, 0x600, 0x700, 0x700 };
        private static readonly int[] Ground = { 0x700, 0x900, 0xB00, 0xD00 };

        // 16:89D0 (the passer's angle $04B0 < $80: Up, Up-Right, Right, Down-Right) and 16:89E0 (the others): the preset's offset by
        // the held direction (NES pad bits Up 8, Down 4, Left 2, Right 1); $FF none.
        private static readonly byte[] UpOrRight = { 0xFF, 0x20, 0xFF, 0xFF, 0x40, 0x30, 0xFF, 0xFF, 0x00, 0x10, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
        private static readonly byte[] DownOrLeft = { 0xFF, 0x20, 0x28, 0xFF, 0x48, 0x30, 0x38, 0xFF, 0x08, 0x10, 0x18, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };

        // 16:8A00, 8 bytes an offset (7 used): X speed high, low; Y high, low; Z high, low; `$0794`.
        private static readonly byte[] Presets =
        {
            0x00, 0x00, 0xFA, 0x80, 0x06, 0x80, 0x9E,   // $00 Up (89D0)
            0x00, 0x00, 0xFB, 0x00, 0x06, 0x80, 0x9E,   // $08 Up (89E0)
            0x04, 0x89, 0xFB, 0xF7, 0x06, 0x80, 0x0F,   // $10 Up-Right
            0xFB, 0x77, 0xFB, 0xF7, 0x06, 0x80, 0x1F,   // $18 Up-Left
            0x06, 0x00, 0x00, 0x00, 0x06, 0x80, 0x1E,   // $20 Right
            0xFA, 0x00, 0x00, 0x00, 0x06, 0x80, 0x2E,   // $28 Left
            0x04, 0x89, 0x04, 0x09, 0x06, 0x80, 0x2D,   // $30 Down-Right
            0xFB, 0x77, 0x04, 0x09, 0x06, 0x80, 0x3D,   // $38 Down-Left
            0x00, 0x00, 0x05, 0x00, 0x06, 0x80, 0xDE,   // $40 Down (89D0)
            0x00, 0x00, 0x05, 0x80, 0x06, 0x80, 0xDE,   // $48 Down (89E0)
        };
    }
}
