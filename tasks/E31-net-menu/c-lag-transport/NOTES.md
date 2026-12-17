# E31.c LagTransport — notes

## Files
- `src/Game.Net/Transport/LagTransport.cs` (new): `LagTransport : ITransport`, an engine-free decorator.
- `tests/Game.Net.Tests/Transport/LagTransportTests.cs` (new): 6 tests over `MemoryNetwork`/`MemoryTransport`.

## API
```csharp
new LagTransport(ITransport inner, Func<long>? clock = null, int seed = 0, int pingMs = 0, int jitterMs = 0, int lossPercent = 0)
void Set(int pingMs, int jitterMs, int lossPercent)   // ping, jitter >= 0; loss 0..100; else ArgumentOutOfRangeException
int PingMs, JitterMs, LossPercent { get; }
int PendingCount { get; }                              // queued both ways
// ITransport: Send, Poll, Connected, Disconnected, Received, Disconnect, Address (inner), RoundTripMs (inner + PingMs; -1 stays -1), Dispose (disposes inner)
```
`clock == null` uses a `Stopwatch` started in the constructor.

## Behaviour
- Each direction (outgoing in `Send`, incoming in the inner `Received`) gets a one-way delay of `ping/2 + uniform(-jitter..+jitter)`,
  clamped at 0, and a loss draw of `lossPercent`.
- Unreliable: lost = dropped; jitter may reorder. Reliable and Bulk: never dropped; a "lost" one gets `+ping` (one more round
  trip). Reliable: due time is raised to the last queued Reliable of the same peer and direction, and ties are delivered in
  send order, so it never overtakes. Bulk is unordered (as LiteNetLib's ReliableUnordered).
- `Poll`: flushes due outgoing packets to `inner.Send`, calls `inner.Poll`, then delivers due incoming packets (by due time,
  then arrival order).
- Pass-through: a packet whose delay is 0 and that would not overtake a queued Reliable packet goes straight to `inner.Send` /
  `Received` (no `Poll` needed on the send side). With zero settings no random draws are made: behaviour equals the inner transport.
- `Connected`/`Disconnected` pass at once. On a peer's disconnect (either side) its queued packets both ways are dropped, and
  packets of it taken for delivery in the current `Poll` are skipped, so nothing arrives after `Disconnected`.
- `Set` affects packets from now on; queued packets keep their due times (a new short delay can let an Unreliable packet
  overtake older ones; Reliable still waits for the earlier ones).
- Random: SplitMix64 seeded like `MemoryNetwork`; per packet one draw for loss (only if loss > 0), then one for jitter (only if
  jitter > 0).

## Decisions
- One extra round trip per "lost" reliable packet (no repeated loss draws), as the card says.
- Delay granularity is the caller's poll rate: a packet due at t is delivered at the first `Poll` with clock >= t.

## Tests
`python scripts/task.py test Game.Net.Tests "LagTransport"`: 6 passed, about 1.1 s.
- `LagTransportDelaysBothWays`: ping 100 → client→server at 50 ms, server→client at +50 ms; `RoundTripMs` = 100.
- `LagTransportLosesUnreliableAtTheSetRatio`: seed 11, 20/5/10%: 10 000 Unreliable each way, arrivals 9 000 ± 300 both ways,
  no duplicates, reordered.
- `LagTransportNeverLosesReliableAndKeepsItsOrder`: seed 7, 60/40/30%: 2 000 Reliable each way all in order, 2 000 Bulk all
  arrive, some Bulk later than ping/2 + jitter (the extra round trip).
- `LagTransportTakesNewSettingsWhileConnected`: ping 200 → 20: the new Unreliable overtakes, the new Reliable waits; loss 100%
  drops Unreliable only.
- `LagTransportWithZeroSettingsPassesStraightThrough`: nothing queued, delivered without the wrapper's poll; Address/Disconnect pass.
- `LagTransportDropsAPeersQueueWhenItDisconnects`.

## Handoff (E31.e)
Wrap each debug bot's client transport:
```csharp
var lag = new LagTransport(LiteNetTransport.Connect(address, port), clock, seed: botIndex, bot.PingMs, bot.JitterMs, bot.LossPercent);
var client = new NetClient(lag, RoomKey.FromText(key), Hello.CurrentGameVersion, botName, hash, packList, clock, matchFactory);
// later, from the lobby's per-bot settings: lag.Set(ping, jitter, loss);
```
`NetClient` owns and disposes the transport, and `LagTransport.Dispose` disposes the inner one. Keep a reference to `lag` to call
`Set`. `NetClient.Tick`/`Poll` calls `transport.Poll`, which drives the queues, so no extra pumping is needed; the delay is only as
fine as that tick rate. Pass the same clock as the client's (ms) so due times match.
