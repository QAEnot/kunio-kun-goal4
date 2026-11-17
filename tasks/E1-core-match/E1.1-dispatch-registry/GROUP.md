---
id: E1.1
title: Movement dispatch registry (removes shared edit points)
depends:
---

# E1.1 Movement dispatch registry

Today every newly ported movement handler edits the same lines: the handler lists in
`ClassicMatchStep.Player`/`BallHandler`, the `Handles`/`switch` of `ClassicAirMovement`,
`ClassicPlayerHandlers`, `ClassicGroundMovement`, `ClassicBallCarry`, the `RunCore` switch in
`tests/Game.Core.Tests/ClassicActionMotionTests.cs` and the `[InlineData]` lists of the generic
handler tests. Parallel agents would conflict on every one of them. This group replaces those lists
with registries that each handler file extends on its own, so E1.2/E1.3 leaves touch only new files.

Target design (C# 8, no reflection — it must survive Unity IL2CPP stripping):

```csharp
// src/Game.Core/Movements/ClassicMovementTable.cs
public delegate void ClassicMovementHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom);

internal static partial class ClassicPlayerMovementTable
{
    private static Dictionary<ushort, ClassicMovementHandler> s_handlers;
    static ClassicPlayerMovementTable() { }                    // runs every partial file's field initializers
    internal static bool Add(ushort handler, ClassicMovementHandler run)
    { (s_handlers ?? (s_handlers = new Dictionary<ushort, ClassicMovementHandler>())).Add(handler, run); return true; }
    public static bool TryGet(ushort handler, out ClassicMovementHandler run) => s_handlers.TryGetValue(handler, out run);
    public static IEnumerable<ushort> Handlers => s_handlers.Keys;
}

// any file, e.g. src/Game.Core/Movements/Player/Movement84A8.cs
internal static partial class ClassicPlayerMovementTable
{
    private static readonly bool R84A8 = Add(0x84A8, Movement84A8.Run);
}
```

Gate on top of the handler address where needed (e.g. `ClassicAirMovement.Handles(movement)` today
also checks the movement number): the registered delegate itself throws `NotSupportedException`
for movement numbers it does not cover, and the step treats the handler as ported only when it is
registered. Same pattern for the ball (`ClassicBallMovementTable`, table 06:8CAF) and for the test
side (per-handler generator hints, see E1.1.c).
