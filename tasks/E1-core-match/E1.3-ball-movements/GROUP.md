---
id: E1.3
title: Remaining ball movement handlers (06:8CAF table)
depends: E1.1
---

# E1.3 Remaining ball movement handlers

Same rules as E1.2 with the ball table 06:8CAF (object X = 12): new files
`src/Game.Core/Movements/Ball/BallMovement<ADDR>.cs` (register in `ClassicBallMovementTable`) and
`tests/Game.Core.Tests/Movements/Ball/BallCases<ADDR>.cs`; the generic test is
`ClassicBallRollTests.ContactAndRollingHandlersMatchRom` (12,000 cases).

Registration (E1.1 registry, no shared lists to edit):

```csharp
// src/Game.Core/Movements/Ball/Ball8CE1.cs
namespace Kunio.Game.Core
{
    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8CE1 = Add(0x8CE1, Ball8CE1.Run);
    }
    internal static class Ball8CE1 { internal static void Run(Span<byte> ram, int x, ClassicPrgRom rom) { } }
}

// tests/Game.Core.Tests/Movements/Ball/Cases8CE1.cs
namespace Kunio.Game.Core.Tests;
public static partial class BallMovementCases
{
    private static readonly bool R8CE1 = Case(0x8CE1, 0x0B);   // the ball movement byte $0465 the handler serves
}
```

The generic test enters a registered handler with A = the address high byte (as 8C9D does). Add
`contacts: false` when the routine never changes the ball movement byte or the owner.

Generic test: `--filter "FullyQualifiedName~ContactAndRollingHandlersMatchRom"`.
