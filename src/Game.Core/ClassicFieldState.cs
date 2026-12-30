using System;

namespace Kunio.Game.Core
{
    /// <summary>A live view of the player and ball fields in a match's CPU image.
    /// Keep snapshot extensions outside this view. See research/notes/TYPED_STATE.md.</summary>
    public readonly ref struct ClassicFieldState
    {
        public const int PlayerCount = 12;
        public const int BallIndex = PlayerCount;
        private readonly ReadOnlySpan<byte> _ram;

        public ClassicFieldState(ReadOnlySpan<byte> ram)
        {
            if (ram.Length != ClassicMatch.StateSize)
                throw new ArgumentException("Expected a complete CPU RAM image.", nameof(ram));
            _ram = ram;
        }

        public ClassicFieldObject Player(int index)
        {
            if ((uint)index >= PlayerCount) throw new ArgumentOutOfRangeException(nameof(index));
            return Object(index);
        }

        public ClassicFieldObject Ball => Object(BallIndex);
        public ClassicFieldObject Object(int index)
        {
            CheckObject(index);
            return new ClassicFieldObject(_ram.Slice(index));
        }

        // Ported carry and input code use raw offsets from $04D6 and $0568.
        // These can point outside the roster even before the next owner is known.
        internal ClassicFieldObject LastOwnerSlot => OwnerSlot(LastOwner);
        internal ClassicFieldObject OwnerSlot(byte owner) => new ClassicFieldObject(_ram.Slice(owner));

        // $04D6 survives release. Only the possession bit makes it a current carrier.
        public byte LastOwner => _ram[ClassicLayout.Match.LastOwner];
        public bool Held => (_ram[ClassicLayout.Object.StateFlags + BallIndex] & 0x40) != 0;
        public int Carrier => Held && LastOwner < PlayerCount ? LastOwner : -1;
        public bool Shootout => (_ram[ClassicLayout.Match.Mode] & 0x20) != 0;
        public bool OnField => _ram[ClassicLayout.Match.Screen] == 0 && _ram[ClassicLayout.Match.Subscreen] == 2;
        internal const int MatchFlagsOffset = ClassicLayout.Match.MatchFlags;
        internal byte MatchFlags => _ram[MatchFlagsOffset];
        public bool PauseFlag => MatchFlags >= 0x80;

        internal static void CheckObject(int index)
        {
            if ((uint)index > BallIndex) throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    /// <summary>Unsigned whole coordinate and velocity words. Consumers choose
    /// signed arithmetic explicitly. Coordinate fractions are independent bytes.</summary>
    public readonly ref struct ClassicFieldObject
    {
        // The image contains parallel arrays. Slice once by the object index.
        private readonly ReadOnlySpan<byte> _slot;

        internal ClassicFieldObject(ReadOnlySpan<byte> slot) => _slot = slot;

        internal const int MovementOffset = ClassicLayout.Object.Movement, QueuedActionOffset = ClassicLayout.Object.QueuedAction, NewAngleOffset = ClassicLayout.Object.NewAngle;
        internal const int AnimationOffset = ClassicLayout.Object.Animation, StateOffset = ClassicLayout.Object.StateFlags, FacingOffset = ClassicLayout.Object.Facing;
        internal byte Movement => _slot[MovementOffset];
        internal byte QueuedAction => _slot[QueuedActionOffset];
        internal byte Facing => _slot[FacingOffset];
        internal byte NewAngle => _slot[NewAngleOffset];
        internal byte ActionTimer => _slot[ClassicLayout.Object.ActionTimer];
        internal bool OnScreen => _slot[ClassicLayout.Object.Visibility] != 0;
        internal byte StateFlags => _slot[StateOffset];
        internal byte HeightLow => FieldWord.Z.ReadLow(_slot);
        internal byte HeightHigh => FieldWord.Z.ReadHigh(_slot);
        internal bool Descending => FieldWord.VelocityZ.ReadHigh(_slot) >= 0x80;

        public bool Active => (_slot[AnimationOffset] & 0x7F) != 0x7F;
        public ushort X => FieldWord.X.Read(_slot);
        public ushort Y => FieldWord.Y.Read(_slot);
        public ushort Z => FieldWord.Z.Read(_slot);
        public ushort VelocityX => FieldWord.VelocityX.Read(_slot);
        public ushort VelocityY => FieldWord.VelocityY.Read(_slot);
        public ushort VelocityZ => FieldWord.VelocityZ.Read(_slot);
    }

    /// <summary>Writes only the named fields. Word setters write low byte first.
    /// Kickoff resets follow the original store order. Construction requires a writable image.</summary>
    public readonly ref struct ClassicFieldEditor
    {
        private readonly Span<byte> _ram;

        public ClassicFieldEditor(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            _ram = ram;
        }

        public void SetX(int index, int value) => Write(index, FieldWord.X, value);
        public void SetY(int index, int value) => Write(index, FieldWord.Y, value);
        public void SetZ(int index, int value) => Write(index, FieldWord.Z, value);
        public void SetVelocityX(int index, int value) => Write(index, FieldWord.VelocityX, value);
        public void SetVelocityY(int index, int value) => Write(index, FieldWord.VelocityY, value);
        public void SetVelocityZ(int index, int value) => Write(index, FieldWord.VelocityZ, value);

        internal void SetPauseFlag(bool paused)
        {
            ref byte flags = ref _ram[ClassicFieldState.MatchFlagsOffset];
            if (paused) flags |= 0x80;
            else flags &= 0x7F;
        }

        // 00:BB99..BBA2. The last owner survives.
        internal void ResetBallForKickoff()
        {
            _ram[ClassicLayout.Object.Health + ClassicFieldState.BallIndex] = 0; // HP
            _ram[ClassicLayout.Object.ActionTimer + ClassicFieldState.BallIndex] = 0; // Action timer
            _ram[ClassicLayout.Match.ElectricTimer] = 0; // Electric ball timer
            _ram[ClassicLayout.Match.WetTimer] = 0; // Wet ball timer
        }

        internal void SetSpriteSet(int index, byte spriteSet)
        {
            ClassicFieldState.CheckObject(index);
            _ram[ClassicLayout.Object.SpriteSet + index] = spriteSet;
        }

        // 00:BCC0..BCFC resets the same columns for all players and the ball.
        // Leave the current angle intact until the movement routine adopts the new one.
        internal void ResetKickoffMotion(int index, byte facing)
        {
            ClassicFieldState.CheckObject(index);
            var slot = _ram.Slice(index);
            slot[ClassicFieldObject.AnimationOffset] = 0x7F;
            slot[ClassicFieldObject.StateOffset] = 0;
            FieldWord.VelocityX.WriteHighFirst(slot, 0, 0);
            FieldWord.VelocityY.WriteHighFirst(slot, 0, 0);
            FieldWord.VelocityZ.WriteHighFirst(slot, 0, 0);
            FieldWord.Gravity.WriteHighFirst(slot, 0, 0);
            slot[ClassicLayout.Object.XFraction] = 0; // X, Y and Z fractions
            slot[ClassicLayout.Object.YFraction] = 0;
            slot[ClassicLayout.Object.ZFraction] = 0;
            FieldWord.Z.Write(slot, 0);
            slot[ClassicFieldObject.FacingOffset] = facing;
        }

        internal void SetMovement(int index, byte value)
        {
            ClassicFieldState.CheckObject(index);
            _ram[ClassicFieldObject.MovementOffset + index] = value;
        }

        internal void SetQueuedAction(int index, byte value)
        {
            ClassicFieldState.CheckObject(index);
            SetQueuedActionAtOffset((byte)index, value);
        }

        // SetProfileVelocity uses the current movement angle, which can differ
        // from the direction requested by the controller for the next action.
        internal void SetMovementAngle(int index, byte angle)
        {
            ClassicFieldState.CheckObject(index);
            _ram[ClassicLayout.Object.MovementAngle + index] = angle;
        }

        internal void SetNewAngle(int index, byte angle)
        {
            ClassicFieldState.CheckObject(index);
            SetNewAngleAtOffset((byte)index, angle);
        }

        // Raw byte offsets in the original routers can address adjacent columns.
        internal void SetQueuedActionAtOffset(byte offset, byte value) =>
            _ram[ClassicFieldObject.QueuedActionOffset + offset] = value;

        internal void SetNewAngleAtOffset(byte offset, byte value) =>
            _ram[ClassicFieldObject.NewAngleOffset + offset] = value;

        private void Write(int index, FieldWord field, int value)
        {
            ClassicFieldState.CheckObject(index);
            field.Write(_ram.Slice(index), value);
        }

        public void SetGroundPosition(int index, int x, int y)
        {
            ClassicFieldState.CheckObject(index);
            var slot = _ram.Slice(index);
            FieldWord.X.Write(slot, x);
            FieldWord.Y.Write(slot, y);
        }

        public void SetPlanarVelocity(int index, ushort x, ushort y)
        {
            ClassicFieldState.CheckObject(index);
            var slot = _ram.Slice(index);
            FieldWord.VelocityX.Write(slot, x);
            FieldWord.VelocityY.Write(slot, y);
        }
    }

    internal readonly struct FieldWord
    {
        internal static readonly FieldWord X = new FieldWord(ClassicLayout.Object.XLow, ClassicLayout.Object.XHigh);
        internal static readonly FieldWord Y = new FieldWord(ClassicLayout.Object.YLow, ClassicLayout.Object.YHigh);
        internal static readonly FieldWord Z = new FieldWord(ClassicLayout.Object.ZLow, ClassicLayout.Object.ZHigh);
        internal static readonly FieldWord VelocityX = new FieldWord(ClassicLayout.Object.VelocityXLow, ClassicLayout.Object.VelocityXHigh);
        internal static readonly FieldWord VelocityY = new FieldWord(ClassicLayout.Object.VelocityYLow, ClassicLayout.Object.VelocityYHigh);
        internal static readonly FieldWord VelocityZ = new FieldWord(ClassicLayout.Object.VelocityZLow, ClassicLayout.Object.VelocityZHigh);
        internal static readonly FieldWord Gravity = new FieldWord(ClassicLayout.Object.GravityLow, ClassicLayout.Object.GravityHigh);

        private readonly int _low, _high;

        private FieldWord(int low, int high) => (_low, _high) = (low, high);
        internal ClassicWord At(Span<byte> image, int index) => new ClassicWord(image, _low + index, _high + index);
        internal byte ReadLow(ReadOnlySpan<byte> slot) => slot[_low];
        internal byte ReadHigh(ReadOnlySpan<byte> slot) => slot[_high];
        internal void WriteLow(Span<byte> slot, int value) => slot[_low] = unchecked((byte)value);
        internal void WriteHigh(Span<byte> slot, int value) => slot[_high] = unchecked((byte)value);

        // The held-pass shot and kickoff reset store each velocity pair in this order.
        internal void WriteHighFirst(Span<byte> slot, byte high, byte low)
        {
            slot[_high] = high;
            slot[_low] = low;
        }

        internal ushort Read(ReadOnlySpan<byte> slot) => (ushort)(slot[_low] | slot[_high] << 8);
        internal void Write(Span<byte> slot, int value)
        {
            slot[_low] = unchecked((byte)value);
            slot[_high] = unchecked((byte)(value >> 8));
        }
    }
}
