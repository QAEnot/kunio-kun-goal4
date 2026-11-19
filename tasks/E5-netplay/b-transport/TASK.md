---
id: E5.b
title: Transport wrapper (LiteNetLib) and in-memory test transport
status: deferred
estimate: 60m
depends: E5.a
scope: src/Game.Net/Game.Net.csproj; src/Game.Net/Transport/; tests/Game.Net.Tests/Game.Net.Tests.csproj; tests/Game.Net.Tests/Transport/; Kunio.sln; tasks/E5-netplay/b-transport/
owner:
assignee:
needs:
---

# E5.b Transport wrapper (LiteNetLib) and in-memory test transport

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2: deferred until M1 is done (the coordinator sets `status: todo` and `assignee:` then).

## Goal
`ITransport` abstracts the two channels of NETPLAY.md §2 with a LiteNetLib implementation and an in-memory implementation that simulates latency, jitter and loss deterministically (seeded), plus the new test project `tests/Game.Net.Tests`.

## Context
Every later E5 leaf tests against the in-memory transport, so its behaviour must be reproducible from a seed. LiteNetLib is MIT; `src/Game.Net` targets netstandard2.1 (LiteNetLib supports netstandard2.0).

## Read first
- `docs/NETPLAY.md` §2
- LiteNetLib README: `NetManager`, `EventBasedNetListener`, `ConnectionRequest`, `DeliveryMethod`
- `tests/Game.Content.Tests/Game.Content.Tests.csproj` (test project template)

## Steps
1. Add `LiteNetLib` (pin an exact 1.x version from NuGet) to `src/Game.Net/Game.Net.csproj`.
2. `src/Game.Net/Transport/ITransport.cs`: `interface ITransport : IDisposable { void Send(int peer, int channel, ReadOnlySpan<byte> data); void Poll(); event Action<int> Connected; event Action<int, string> Disconnected; event Action<int, int, ReadOnlyMemory<byte>> Received; void Disconnect(int peer); }` (peer ids are ints chosen by the transport).
3. `LiteNetTransport.cs`: server (`Listen(port, Func<IPEndPoint,bool> allow)`) and client (`Connect(host, port)`) modes; channel 0 = `ReliableOrdered`, channel 1 = `Unreliable`; the allow callback runs in `ConnectionRequestEvent` before `Accept`; LiteNetLib's connection key is not used (accept with an empty key).
4. `MemoryNetwork.cs` + `MemoryTransport.cs`: a shared virtual clock (`Advance(ms)`), per-link latency (ms), jitter (ms), loss (0..1) from a seeded `Random`; channel 0 is never lost and stays ordered, channel 1 may be lost and reordered.
5. `tests/Game.Net.Tests` (xunit, net8.0, references `src/Game.Net`), add it to `Kunio.sln`. Tests: `MemoryTransportDeliversReliableInOrder`, `MemoryTransportLosesOnlyUnreliable` (10 000 packets, loss 0.1 → 9 000 ± 300 arrive), `SameSeedSameDelivery`, `LiteNetLoopback` (real sockets on 127.0.0.1, one message each way on both channels, allow callback rejects a second endpoint).

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).
- Do not implement messages or game logic here (E5.c+).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Transport"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all transport tests pass; the solution still passes.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.b: <summary>`.
