using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Four live pad slots in the CPU image. HumanControl owns all twelve
    /// records, including the final press counter that never enters this window.</summary>
    internal readonly ref struct ClassicPadWindow
    {
        private const int Slots = ClassicPadPoll.PadCount;
        private const int Press = ClassicLayout.Table.PadPress;
        private const int Assignment = ClassicLayout.Table.Assignment;
        private const int Control = ClassicLayout.Object.Control;
        private const int SavedKeepers = ClassicLayout.Side.SavedKeeper;
        private const int Gestures = 0x56C;
        private const int Pending = Gestures + 2 * Slots;
        private const int PendingAge = Gestures + 3 * Slots;
        internal const int GestureCount = 7;
        private readonly Span<byte> _ram;

        internal ClassicPadWindow(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            _ram = ram;
        }

        internal Span<byte> Assignments => _ram.Slice(Assignment, Slots);
        internal Span<byte> Holds => _ram.Slice(ClassicLayout.Table.PadHold, Slots);
        internal Span<byte> Presses => _ram.Slice(Press, Slots);
        internal Span<byte> RawPadsThreeAndFour => _ram.Slice(0x0C, 2);
        internal Span<byte> ActionHolds => _ram.Slice(Gestures, Slots);
        internal Span<byte> ActionEdges => _ram.Slice(Gestures + Slots, Slots);
        internal Span<byte> PendingButtons => _ram.Slice(Pending, Slots);
        internal Span<byte> PendingFrameCounts => _ram.Slice(PendingAge, Slots);
        internal Span<byte> RepeatedDirections => _ram.Slice(Gestures + 4 * Slots, Slots);
        internal Span<byte> PreviousDirections => _ram.Slice(Gestures + 5 * Slots, Slots);
        internal Span<byte> RepeatFrameCounts => _ram.Slice(Gestures + 6 * Slots, Slots);

        internal static byte Pressed(ReadOnlySpan<byte> ram, int slot) => ram.Slice(Press, Slots)[slot];
        internal static byte Assigned(ReadOnlySpan<byte> ram, int slot) => ram.Slice(Assignment, Slots)[slot];
        internal static int FirstSlot(ReadOnlySpan<byte> ram, byte owner) => ram.Slice(Assignment, Slots).IndexOf(owner);
        internal static byte PendingButton(ReadOnlySpan<byte> ram, int slot) => ram.Slice(Pending, Slots)[slot];
        internal static byte PendingFrames(ReadOnlySpan<byte> ram, int slot) => ram.Slice(PendingAge, Slots)[slot];

        // 00:BB35 writes once before testing $5D. A raw count above four can
        // reach adjacent columns. Ordinary callers still use the bounded slots.
        internal byte KickoffCount => _ram[ClassicLayout.Match.PadCount];
        internal void WriteKickoffAssignment(byte offset, byte owner) => _ram[Assignment + offset] = owner;

        internal void ClearGestures() => _ram.Slice(Gestures, GestureCount * Slots).Clear();

        // 04:B4E3 and 04:B8C3 copy the same five bytes after updating gestures.
        internal void CopyToRouterScratch(int slot)
        {
            _ram[0x1D] = Holds[slot];
            _ram[0x1E] = Presses[slot];
            _ram[0x1F] = ActionHolds[slot];
            _ram[0x20] = ActionEdges[slot];
            _ram[0x21] = RepeatedDirections[slot];
        }

        internal static void CopyGestures(ReadOnlySpan<byte> ram, int slot, Span<byte> record)
        {
            CheckSlot(slot);
            for (int i = 0; i < GestureCount; i++) record[2 + i] = ram[Gestures + i * Slots + slot];
        }

        internal void Store(int slot, Span<byte> record)
        {
            record[0] = Holds[slot];
            record[1] = Presses[slot];
            CopyGestures(_ram, slot, record);
        }

        internal void Load(int slot, ReadOnlySpan<byte> record)
        {
            CheckSlot(slot);
            Holds[slot] = record[0];
            Presses[slot] = record[1];
            for (int i = 0; i < GestureCount; i++) _ram[Gestures + i * Slots + slot] = record[2 + i];
        }

        private static void CheckSlot(int slot)
        {
            if ((uint)slot >= Slots) throw new ArgumentOutOfRangeException(nameof(slot));
        }

        private Span<byte> PlayerFlags => _ram.Slice(Control, ClassicFieldState.PlayerCount);
        internal static bool IsCpu(ReadOnlySpan<byte> ram, int obj) =>
            (ram.Slice(Control, ClassicFieldState.PlayerCount)[obj] & 0x80) != 0;

        // The original router, a pass or a juggle can use the raw object offset.
        // It is a byte from the image, not necessarily a valid player index.
        internal static bool IsCpuAtOwnerOffset(ReadOnlySpan<byte> ram, byte owner) =>
            (ram[Control + owner] & 0x80) != 0;

        internal bool IsCpu(int obj) => IsCpu(_ram, obj);
        internal void SetCpu(int obj, bool cpu)
        {
            ref byte flags = ref PlayerFlags[obj];
            flags = (byte)((flags & 0x7F) | (cpu ? 0x80 : 0));
        }

        internal void SaveKeepers()
        {
            _ram[SavedKeepers] = (byte)(PlayerFlags[10] & 0x80);
            _ram[SavedKeepers + 1] = (byte)(PlayerFlags[11] & 0x80);
        }

        // Animation $F2 ORs the entire saved byte after clearing the CPU bit.
        internal void RestoreKeeper(int side)
        {
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            ref byte flags = ref PlayerFlags[10 + side];
            flags = (byte)((flags & 0x7F) | _ram[SavedKeepers + side]);
        }

        // Only a shootout limits control to the objects resident in the four slots.
        internal void ApplyAssignments()
        {
            for (int x = 0; x < ClassicFieldState.PlayerCount; x++)
                SetCpu(x, Assignments.IndexOf((byte)x) < 0);
        }
    }
}
