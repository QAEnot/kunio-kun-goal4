using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Kunio.Game.Core
{
    /// <summary>A complete movement handler: runs the handler of object <paramref name="objectIndex"/>
    /// after the dispatcher resolved it (06:802D for players, 06:8C9D for the ball).</summary>
    public delegate void ClassicMovementHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom);

    /// <summary>
    /// Ported player movement handlers by handler address (table 06:803F via 06:802D).
    /// Every file that ports a handler registers it with a static field in its own
    /// <c>partial</c> declaration of this class:
    /// <code>private static readonly bool R84A8 = Add(0x84A8, Movement84A8.Run);</code>
    /// The optional <c>covers</c> gate restricts a handler address to the movement numbers
    /// whose code paths are ported (several movement numbers can share one address).
    /// No reflection, so the table survives IL2CPP stripping.
    /// </summary>
    public static partial class ClassicPlayerMovementTable
    {
        // No initializer: partial field initializers run in an unspecified file order, so the
        // dictionary is created by the first Add instead.
        private static Dictionary<ushort, ClassicMovementEntry>? s_handlers;

        static ClassicPlayerMovementTable() { }

        internal static bool Add(ushort handler, ClassicMovementHandler run, Func<int, bool>? covers = null) =>
            ClassicMovementEntry.Add(ref s_handlers, handler, run, covers);

        /// <summary>The ported handler for <paramref name="handler"/> and movement number
        /// <paramref name="movement"/> (bits 0..6), or false when the host must run the ROM.</summary>
        public static bool TryGet(ushort handler, int movement, [NotNullWhen(true)] out ClassicMovementHandler? run) =>
            ClassicMovementEntry.TryGet(s_handlers, handler, movement, out run);

        public static IEnumerable<ushort> Handlers => s_handlers!.Keys;
    }

    internal sealed class ClassicMovementEntry
    {
        private readonly ClassicMovementHandler _run;
        private readonly Func<int, bool>? _covers;

        private ClassicMovementEntry(ClassicMovementHandler run, Func<int, bool>? covers)
        {
            _run = run;
            _covers = covers;
        }

        internal static bool Add(ref Dictionary<ushort, ClassicMovementEntry>? table, ushort handler,
                                 ClassicMovementHandler run, Func<int, bool>? covers)
        {
            if (table == null) table = new Dictionary<ushort, ClassicMovementEntry>();
            table.Add(handler, new ClassicMovementEntry(run ?? throw new ArgumentNullException(nameof(run)), covers));
            return true;
        }

        internal static bool TryGet(Dictionary<ushort, ClassicMovementEntry>? table, ushort handler, int movement,
                                    [NotNullWhen(true)] out ClassicMovementHandler? run)
        {
            run = null;
            if (table == null || !table.TryGetValue(handler, out var entry)) return false;
            if (entry._covers != null && !entry._covers(movement)) return false;
            run = entry._run;
            return true;
        }
    }
}
