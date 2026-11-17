using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Ported ball movement handlers by handler address (table 06:8CAF via 06:8C9D); the same
    /// registration pattern as <see cref="ClassicPlayerMovementTable"/>:
    /// <code>private static readonly bool R8CE1 = Add(0x8CE1, Ball8CE1.Run);</code>
    /// </summary>
    public static partial class ClassicBallMovementTable
    {
        private static Dictionary<ushort, ClassicMovementEntry>? s_handlers; // no initializer, see the player table

        static ClassicBallMovementTable() { }

        internal static bool Add(ushort handler, ClassicMovementHandler run, Func<int, bool>? covers = null) =>
            ClassicMovementEntry.Add(ref s_handlers, handler, run, covers);

        public static bool TryGet(ushort handler, int movement, [NotNullWhen(true)] out ClassicMovementHandler? run) =>
            ClassicMovementEntry.TryGet(s_handlers, handler, movement, out run);

        public static IEnumerable<ushort> Handlers => s_handlers!.Keys;
    }
}
