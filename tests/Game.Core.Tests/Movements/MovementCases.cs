namespace Kunio.Game.Core.Tests;

/// <summary>
/// Cases of the generic player handler ROM differential test
/// (<see cref="ClassicGroundMovementTests.IdleAndMoveMatchCompleteRomCallsOnBoundedMatchStates"/>).
/// Each handler contributes its cases from its own file under <c>Movements/Player/</c>:
/// <code>private static readonly bool R84A8_28 = Case(0x84A8, 0x28, i => (byte)(i / 2 % 2));</code>
/// <c>subtype</c> bounds the animation subtype $046C,X of case <c>i</c> (default <c>i % 8</c>) when the
/// handler's animation script only lists a few subtypes.
/// </summary>
public static partial class PlayerMovementCases
{
    private static Dictionary<(ushort Entry, byte Movement), Func<int, byte>?>? s_cases; // no initializer (partial order)

    static PlayerMovementCases() { }

    internal static bool Case(ushort entry, byte movement, Func<int, byte>? subtype = null)
    {
        (s_cases ??= new()).Add((entry, movement), subtype);
        return true;
    }

    public static IEnumerable<object[]> All() =>
        s_cases!.Keys.OrderBy(k => k.Entry).ThenBy(k => k.Movement).Select(k => new object[] { k.Entry, k.Movement });

    internal static byte Subtype(ushort entry, byte movement, int i) =>
        s_cases![(entry, movement)] is { } subtype ? subtype(i) : (byte)(i % 8);
}

/// <summary>
/// Cases of <see cref="ClassicBallRollTests.ContactAndRollingHandlersMatchRom"/>, one file per entry under
/// <c>Movements/Ball/</c>: <c>Case(0x8D6A, 0x03)</c> fixes the ball movement byte; without it the
/// test varies it (<c>3 + i % 0x15</c>).
/// </summary>
public static partial class BallMovementCases
{
    private static Dictionary<ushort, (int Movement, bool Contacts)>? s_cases;

    static BallMovementCases() { }

    /// <param name="contacts">false when the routine never changes the ball movement byte or the owner
    /// (the test otherwise requires that at least 1 % of the states do).</param>
    internal static bool Case(ushort entry, int movement = -1, bool contacts = true)
    {
        (s_cases ??= new()).Add(entry, (movement, contacts));
        return true;
    }

    internal static bool ExpectsContacts(ushort entry) => s_cases![entry].Contacts;

    public static IEnumerable<object[]> All() => s_cases!.Keys.OrderBy(k => k).Select(k => new object[] { k });

    internal static byte Movement(ushort entry, int i) =>
        s_cases![entry].Movement is var m && m >= 0 ? (byte)m : (byte)(3 + i % 0x15);
}
