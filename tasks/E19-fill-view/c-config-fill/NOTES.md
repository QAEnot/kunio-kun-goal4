# E19.c notes: match config version 2 with a view-rule byte

## Files
- `src/Game.Core/Flow/MatchConfig.cs`:
  - `Version = 2`, `Size` 48 → 49;
  - the last byte holds the view rule (0 Classic, 1 Wide, 2 Fill);
  - flag bit 6 (Wide in version 1) is reserved and must be 0;
  - the constructor accepts rules 0..2;
  - the remarks describe the new layout.
- `tests/Game.Core.Tests/Flow/MatchConfigTests.cs`:
  - new tests `EveryViewRuleRoundTrips` and `VersionOneReservedBitAndUnknownRuleAreRejected`;
  - `DefaultBytesAreStable` has the new bytes (version 02, flags 03, `01` at the end);
  - the invalid rule is now 3.
- `docs/NETPLAY.md`: the "Cfg" line names version 2 and the view-rule byte.

## Decisions
- **Version 1 is rejected, not read.** No code stores or sends config bytes yet: the only users of `ToBytes` and
  `Read` are the tests (grep over `src/`, `godot/`, `tests/`). Netplay (E5) starts with version 2.
- **The rule byte is appended at the end,** so the offsets of the other fields stay the same.
- `Read` still accepts only canonical bytes. `ReadAcceptsOnlyCanonicalBytes` passes with the new byte: rules above 2
  and bit 6 throw `FormatException`.

## Tests
- `dotnet test tests/Game.Core.Tests --filter "MatchConfig|Series|GameFlow|MatchStart"`: 56 passed.
- `godot/Kunio.Client.csproj` builds with 0 errors. The client passes `c.ViewRule` through unchanged in
  `MatchConfigs.cs`.

## Hypotheses / open
- The client never sets Fill yet; that is E19.g.

## Handoff
E19.g: Screen "fill" → `viewRule: ClassicViewRule.Fill` in the match config at match start.
