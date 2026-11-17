---
id: E1.2
title: Remaining player movement handlers (06:803F table)
depends: E1.1
---

# E1.2 Remaining player movement handlers

Each leaf ports a few handlers of the player movement table 06:803F as literal Core code in **new
files only**: `src/Game.Core/Movements/Player/Movement<ADDR>.cs` (registers itself in
`ClassicPlayerMovementTable`) and `tests/Game.Core.Tests/Movements/Player/Cases<ADDR>.cs` (ROM
differential cases for the generic handler test). Shared helpers are reused through the map in
`../CONTEXT.md`; a helper that only your handlers need stays private in your file.

Common acceptance for every leaf:
- the generic handler test passes for each movement number of the leaf (12,000 cases, < 5 %
  rejected), with the generator bounded only to states the game produces (document the bound);
- `MesenMatchStepTests` stays green;
- `NOTES.md` lists what each movement does (working names are hypotheses) and the evidence.

Registration (E1.1 registry, no shared lists to edit):

```csharp
// src/Game.Core/Movements/Player/Movement8225.cs
namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R8225 = Add(0x8225, Movement8225.Run);
        // optional gate when several movement numbers share the address and only some are ported:
        // Add(0x8A05, Movement8A05.Run, m => m == 0x3B || m == 0x42);
    }

    internal static class Movement8225
    {
        internal static void Run(Span<byte> ram, int x, ClassicPrgRom rom) { /* 06:8225 */ }
    }
}

// tests/Game.Core.Tests/Movements/Player/Cases8225.cs
namespace Kunio.Game.Core.Tests;
public static partial class PlayerMovementCases
{
    private static readonly bool R8225_06 = Case(0x8225, 0x06);                       // subtype $046C = i % 8
    // private static readonly bool R84A8_28 = Case(0x84A8, 0x28, i => (byte)(i / 2 % 2)); // bounded subtypes
}
```

Run the generic test for your entry:
`--filter "FullyQualifiedName~IdleAndMoveMatchCompleteRomCallsOnBoundedMatchStates"` (all player
cases, ~1 s each) and `--filter "FullyQualifiedName~MesenMatchStepTests"`. Helpers of the existing
classes that handlers commonly need are `internal` (`ClassicAirMovement.Skill/Grounded/Flight/
Tail8521/Tail8A1F/Halve/HalveVerticalVelocity`, `ClassicPlayerHandlers.Tail`, `ClassicGroundMovement.Tail` = 8409).
