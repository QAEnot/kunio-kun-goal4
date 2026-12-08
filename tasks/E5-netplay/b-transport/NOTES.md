# E5.b notes: transport wrapper (LiteNetLib) and in-memory test transport

## Files
- `src/Game.Net/Game.Net.csproj`: `LiteNetLib` pinned to `[1.3.5]` (MIT, netstandard2.1 build).
- `src/Game.Net/Transport/ITransport.cs`:
  - `ITransport`, the interface from the card;
  - `Channels.Reliable` = 0 and `Channels.Unreliable` = 1.
- `src/Game.Net/Transport/LiteNetTransport.cs`:
  - `Listen(port, allow)` (port 0 picks any free port, see `LocalPort`) and `Connect(host, port)`;
  - channel 0 is `ReliableOrdered`, channel 1 is `Unreliable`;
  - peer ids are `NetPeer.Id`.
- `src/Game.Net/Transport/MemoryNetwork.cs`: the virtual clock, `LinkConditions` (latency, jitter, loss) for each
  direction of a link, the seeded generator, and `Connect(client, server)`.
- `src/Game.Net/Transport/MemoryTransport.cs`: the endpoint (`ITransport`).
- `tests/Game.Net.Tests/Transport/`: `MemoryTransportTests` (7 tests) and `LiteNetTransportTests` (1 test).
  - The test project and its `Kunio.sln` entry already existed (from E5.a).

## Decisions and reasons
- **LiteNetLib 1.3.5, not 2.x.**
  - The card asks for a 1.x version, and 1.3.5 is the last one.
  - NuGet also has 2.0.1-2.1.5. Moving to 2.x would be a separate decision.
- **LiteNetLib's connection key is not used.** NETPLAY §2 says it is sent in clear.
  - The allow callback runs in `ConnectionRequestEvent`, then the request is answered with `Accept()` or `Reject()`.
  - A client-mode endpoint rejects every incoming request.
- **Events fire only inside `Poll()`, on the caller's thread.**
  - LiteNetLib: `PollEvents`, with `UnsyncedEvents` left at its default.
  - Memory transport: the same rule, so the game loop needs no locks.
  - Received bytes are copied by the transport; the data passed to the event is valid during the event only.
- **The memory network uses its own generator, SplitMix64**, not `System.Random`. This keeps a seed's draws the same
  on every runtime. Each send makes one draw for loss (channel 1 only, when loss > 0), then one for jitter (only when
  jitter > 0).
- **Ordering in the memory network:**
  - Arrival time is send time + latency + uniform 0..jitter.
  - Channel 0 is clamped so it never arrives before the previous reliable packet in the same direction. It is never
    lost.
  - Packets due by `Now` are delivered by arrival time, then by send order.
- **Connection and disconnection in the memory network:**
  - `Connect` is immediate: both sides see `Connected` at their next poll.
  - `Disconnect` behaves like this:
    - the local side sees `Disconnected("local")` at its next poll;
    - the remote side sees `Disconnected("remote")` on the reliable path, after the reliable data already sent;
    - later sends to that peer are ignored, and nothing more is delivered from it.

## Verification
- `dotnet test tests/Game.Net.Tests -c Release --filter FullyQualifiedName~Transport`: **8 of 8 passed** (1.3 s).
  - `MemoryTransportDeliversReliableInOrder`: 2000 packets with latency 40, jitter 30 and loss 0.5. All arrive, in
    order.
  - `MemoryTransportLosesOnlyUnreliable`: 10 000 packets with loss 0.1. The number that arrive is within
    9 000 ± 300, with no duplicates. On the reliable channel all 10 000 arrive.
  - `MemoryTransportReordersUnreliableWithJitter`: 1000 packets. All arrive, and the order is not the send order.
  - `LatencyHoldsPacketsUntilDue`: a packet with 50 ms latency is held at 49 ms and delivered at 50 ms.
  - `SameSeedSameDelivery`: 3000 mixed packets give the same (time, channel, value) trace for seed 42 twice, and a
    different trace for seed 43.
  - `DisconnectReachesTheOtherSideAfterReliableData` and `ServerTellsClientsApart`: peer ids and per-link latency.
  - `LiteNetLoopback`, real UDP on 127.0.0.1:
    - one message each way on both channels;
    - a second client endpoint is turned away by the allow callback, which sees 2 requests, and the second client
      gets a disconnect reason containing "Reject";
    - a server-side `Disconnect` reaches the client.
- `dotnet build Kunio.sln -c Release`: 0 warnings, 0 errors. The full test suite was not run (agreement: filtered runs).
- The Godot client does not reference `Game.Net` yet, so no client rebuild was needed.

## Open questions
- **The 5 s authentication timeout** (NETPLAY §2) belongs to the handshake (E5.d), not to the transport.
  LiteNetLib's own `DisconnectTimeout` stays at its default of 5000 ms.
- **The memory transport has no allowlist.** Tests of the allowlist use LiteNet (E5.l will use it on the dedicated
  server).

## Handoff
- E5.c (messages) serializes into `ReadOnlySpan<byte>` for `Send`.
- Later leaves test on `MemoryNetwork`: create endpoints, `Connect`, `SetLink` for each client, and drive the clock
  with `Advance` plus `Poll`.
