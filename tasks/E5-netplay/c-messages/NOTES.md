# E5.c notes: messages and binary serializer

## Files
- `src/Game.Net/Messages/MessageType.cs`: type codes of NETPLAY.md §3, and `CloseReason`, `LobbyAction`, `LobbyPhase`, `MenuEditKind`, `CommandId`.
- `src/Game.Net/Messages/Message.cs`: abstract base (`Type`, `Channel`), internal `WriteBody`.
- `src/Game.Net/Messages/Wire.cs`: `SpanWriter`/`SpanReader` (little-endian, `BinaryPrimitives`), strict UTF-8, range checks.
- `src/Game.Net/Messages/HandshakeMessages.cs`: Hello, Challenge, Auth, Welcome, Reject.
- `src/Game.Net/Messages/LobbyMessages.cs`: LobbySlot, LobbyState, LobbyRequest, PeerInfo, MenuEdit, Start.
- `src/Game.Net/Messages/MatchMessages.cs`: Input, Command, ConfirmedStep, StepHash, Confirmed, Ping, CommandRequest, ResyncRequest,
  State (deflate), Leave, Reconnect.
- `src/Game.Net/Messages/MessageCodec.cs`: `Write(Message, Span<byte>)`, `ToBytes`, `Read(ReadOnlySpan<byte>)`, `MaxSize` 8192.
- `src/Game.Net/Game.Net.csproj`: LiteNetLib `[1.3.5]` → `[2.1.5]` (developer, 2026-12-08: "лучше сразу заложиться на современные
  решения, в случае их стабильности"). 2.0 came out in February, 2.1.0-2.1.5 since; netstandard2.1 + net8.0, no dependencies.
  E5.b's `LiteNetTransport` compiled unchanged; the 8 transport tests pass on 2.1.5 (including the real UDP loopback).
- `tests/Game.Net.Tests/Messages/MessageCodecTests.cs` (41 tests); `Game.Net.Tests.csproj` references `Nes.Oracle` (ROM locator).
- `docs/NETPLAY.md` §2-§3: exact sizes and ranges (see below).

## Decisions
- **18 messages, not the card's 16:** the card predates E5.o; §3 also has MenuEdit (0x13) and CommandRequest (0x23). All are implemented.
- **Classes, not `record`s:** under netstandard2.1 the project compiles as C# 8 (see open questions), so no records or `or` patterns.
  Messages are immutable sealed classes, valid by construction (constructors throw `ArgumentException`), so `Write` cannot produce
  bytes `Read` rejects. `Read` wraps every `ArgumentException` (range, bad UTF-8) into `FormatException`.
- **Base class `Message`** instead of `IMessage`: the internal `WriteBody(ref SpanWriter)` stays hidden from other assemblies.
- **Exact lengths:** a message is exactly its layout; trailing bytes are rejected. So every strict prefix of a valid message is
  rejected (tested for every type), which requires explicit lengths everywhere.
- **Command encoding ("Cmd")** was not specified: B id (1..4), B length (0..61), arguments. CommandRequest is one Cmd (≤ 64 bytes as
  §3 said); Confirmed steps carry up to 12 Cmds (one per human: a mass disconnect). The argument meaning is E5.f's.
- **Leave reason 0 = quit** (Reject keeps 1..9). Host player id 0 allowed in LobbyState (dedicated server before the first player).
  Step fields ≥ 0; "last confirmed" fields allow -1 (none yet).
- **LobbyState/Start keep Cfg and Ser as bytes** (`Series` is mutable); the `Config`/`Series` properties parse a fresh copy.
- **State:** the record holds the raw snapshot (`ClassicMatch.SnapshotSize` 2062 or `ExtendedSnapshotSize`), compresses once on
  construction (`DeflateStream`, Optimal) and re-sends the same bytes. Inflating stops one byte past the largest snapshot (a deflate
  bomb of 1 MiB zeros is rejected) and the inflated length must be one of the two sizes.

## Spec changes (NETPLAY.md §3, same commit)
LobbyState ~170 → ≤ 160; Start ~100 → 81; State ≤ ~2300 → ≈ 900; ranges added (human 1..12, counts, -1 = none, Leave 0); "Cmd"
defined; the serializer and its rejection rules named; §2 LiteNetLib 2.x pinned 2.1.5.

## Verification
- `dotnet test tests/Game.Net.Tests -c Release --filter FullyQualifiedName~Messages`: 41/41 passed (ROM present, nothing skipped).
  - `EveryMessageRoundTrips`: 18 types × 1000 random messages (State 100: random snapshots deflate slowly); encode → decode → encode
    gives the same bytes; `FieldsSurviveTheRoundTrip` checks fields of Hello, LobbyState, Confirmed.
  - `LayoutIsLittleEndianAsSpecified`: Input, Ping and Confirmed against hand-written bytes.
  - `SizesMatchTheSpec`: Challenge 21, Auth 49, Welcome 50, LobbyRequest 4, Ping 13, ResyncRequest 5, Leave 2, Reconnect 21, Start 81,
    Input 11+n (n 1..16), Confirmed 7+13n / +12 (n 1..8); maxima Hello 69, Reject 35, PeerInfo 66, MenuEdit 260, CommandRequest 64,
    LobbyState 160; channels (Input, Confirmed, Ping on 1).
  - `MalformedIsRejected`: 18 types × 20 messages, every prefix and one trailing byte throw.
  - `FieldsOutOfRangeAreRejected`: unknown types, counts 0/17 and 0/9, has-hash 2, reasons, actions, kinds, commands, phases, flags,
    config version, 33-byte string, invalid UTF-8, bad deflate, short snapshot, deflate bomb.
  - `StateCompresses` (ROM match, team 0 vs 3, random pads, every 300 steps up to 1800): 815, 850, 851, 860, 868, 882 bytes
    (limit 1200).
- Transport tests on LiteNetLib 2.1.5: 8/8.

## Open questions
- `Directory.Build.props` sets `LangVersion 9.0` on a `TargetFramework` condition, but props are imported before the project sets
  `TargetFramework`, so netstandard2.1 projects compile as C# 8 (the compiler said so). Harmless; fix it (move to
  `Directory.Build.targets`) only if C# 9 is wanted, which needs a check of Unity compatibility.
- PeerInfo's pack list is one S (≤ 32 bytes): too short for many mods. E5.e may need a longer field (a protocol change).
- Confirmed with many commands can exceed a UDP MTU (worst case 6 170 bytes); E5.f must send fewer steps per packet when
  commands are large. Commands are rare, so not a concern in normal play.

## Handoff
E5.d (auth) uses Hello/Challenge/Auth/Welcome/Reject; E5.e (lobby) LobbyState/LobbyRequest/PeerInfo/MenuEdit/Start; E5.g (rollback)
Input/Confirmed/Command. `MessageCodec.ToBytes(m)` then `transport.Send(peer, m.Channel, bytes)`.
