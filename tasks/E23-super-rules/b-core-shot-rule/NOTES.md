# E23.b notes

## Files
- `src/Game.Core/Flow/T358Supers.cs` (new): `ShotRule { Original, Hack }`; `T358Supers` (state `$0725/$0726/$0776` kept out of RAM,
  3 bytes in the snapshot; tables: zones, threshold, chain links, scripts of new supers; Tick, CloseWindow, OneTouch, Facing).
- `src/Game.Core/ClassicShot.cs`: hooks in ChooseSuper (facing, zones, window, threshold; also the passes' `$078F` reset of 3D:6439),
  SuperPhysics (subtype), NextSuper (links, `$FF` held), Animate (script of a new super).
- `src/Game.Core/ClassicBallContact.cs` (AD73: OneTouch), `ClassicMatchStep.cs` (Tick before the objects), `ClassicPadPoll.cs`
  (`ClassicStepState.Supers`, `CurrentSupers`), `ClassicMatch.cs` (snapshot + 3 bytes, hash).
- `src/Game.Core/Flow/MatchConfig.cs` (version 3, last byte the shot rule, default Hack), `MatchRules.cs` (`ShotRule`).
- Tests: `tests/Game.Core.Tests/Flow/T358SupersTests.cs` (new), `MatchConfigTests.cs`, `HumanControlTests.cs`,
  `tests/Game.Net.Tests/Messages/MessageCodecTests.cs`; `docs/NETPLAY.md` (Cfg version 3, Start 216-248, LobbyState <= 328).

## Findings
- The hack's RAM bytes `$0725/$0726/$0776` are the original's sound driver RAM ($0700-$07FF tables): writing them broke the sound
  (command $FF). The state lives in `ClassicStepState.Supers` instead (snapshot `SnapshotSize` 2062 -> 2065).
- The per-character table equals the original's lookup (E23.a), so it is not ported.
- Deviation: a chain link `$FF` (after $2C, $30) would make super $7F in the hack, whose row is code bytes; the remake holds the
  super instead. New supers $2C/$2E/$2F/$30 show the original's script of the link they replace ($13/$04/$12/$13).

## Tests
- Game.Core.Tests "T358Supers|MatchConfig|T358Passes|ClassicShot|HumanControl|ClassicMatch|Snapshot": 93/93; "Flow": 136/136.
- Game.Net.Tests "MessageCodec|Lobby|Snapshot|Resync|Start": 73/73. Game.Presentation.Tests "Rules|Match": 43 passed, 1 skipped.
- Hash of a match that never used the hack's state is unchanged (`ClassicSnapshotAndHashUnchanged`).

## Handoff (E23.c)
- `MatchConfig(shotRule:)` takes the setting; `new MatchRules(config)` carries it. Offline and host paths must pass the client
  setting; the dedicated server needs an option. Default Hack everywhere.
