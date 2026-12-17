# E30.s notes

## Files
- `src/Game.Net/Transport/LiteNetTransport.cs`: bulk messages go in turn over 8 LiteNetLib channels (`BulkChannels`); the client names
  its count in the connection request, learns the server's from the channels it receives on; an older peer gets channel 0 only.
- `src/Game.Update/DownloadWindow.cs` (new): how many requests may be in flight, by how promptly the link answers (8 to 128).
- `src/Game.Update/PackageDownloader.cs`: uses it; files no disk has are asked for at once, the copies and their SHA-256 run meanwhile.
- `src/Game.Net/Update/UpdateTransfer.cs`: queue of 256 a peer (was 128). `UpdateReleaseSmoke.cs`: requests in flight by second.
- `docs/UPDATES.md` §4, `docs/NETPLAY.md` §2.

## Confirmed: what limited it
LiteNetLib 2.1.5 keeps at most 64 packets (about 1 KB each) unacknowledged per channel and sends on a 15 ms tick. Evidence: the old
runs' steady rate is exactly 832 chunks a second = 13 x 64; a client window of 128 instead of 64 changed nothing (2.78 -> 2.80 MiB/s);
a 1 ms tick gave 7.6 MiB/s. The card's hypothesis (the downloader's 64 requests) is refuted.

## Numbers
Two real builds, `scripts/Test-UpdateRelease.ps1`, UDP on localhost (the server's limit 4 MB/s = 3.81 MiB/s), 0 resent, 0 duplicates:
| | time | rate |
|---|---|---|
| E30.r | 17.0 s | 2.72 MiB/s |
| 8 channels, adaptive window (2 runs) | 14.3 s | 3.24, 3.25 |
| the same, `-Rate 100` | 4.4 s | 10.55 |
| and requests during the copies (final, 1 run) | 12.3 s | 3.79 |

Benchmark (not in the repository: the real LiteNetTransport and UpdateTransfer through a UDP relay), MiB/s:
| link | before | after |
|---|---|---|
| 0 ms | 2.80 | 3.79 |
| 50 ms round trip | 0.75-0.81 | 3.67 |
| 100 ms | 0.40 | 3.08 |
| 50 ms, 1 % loss | 0.52 | 2.31 |
| 1 MB/s, 64 KB buffer | 0.53 | 0.51 |
| 1 MB/s, 256 KB buffer | 0.45 | 0.83 |
| 250 KB/s | 0.16 | 0.16 |

- A fixed window of 128 over 8 channels lost over half the packets on a narrow link (2900-6400 drops in 5 s); the adaptive one loses
  640-1150, nearly all in the first second.
- With 8 channels the small manifests overtake the client's: the editor's exe (110 MB) was copied first and no file was asked for
  during 2 s (0.8 s before). Hence the split of planning and copying.

## Hypotheses
- Real internet links behave like the relay. Not tried: no run between two machines, and the two-build run had no simulated latency.

## Deviations from the card
- Scope extended to the transport (the cause is there). The 50 ms numbers come from the benchmark, not from the game's client.
- Compatibility with older versions is covered by tests with one-channel peers, not by a run against a released 0.1.x build.

## Tests
- `Game.Update.Tests` "Download": 22/22 (new: the window, 4; requests during the copies and a damaged local file, 1).
- `Game.Net.Tests` "LiteNet|UpdateSmoke|UpdateTransfer|LateUpdate|LagTransport": 27/27 (new: 8 channels; older client and server).
- `Test-UpdateRelease.ps1`: `UPDATE RELEASE ok`. In the final run B was the build made before the last change, which is client only.

## Handoff
- On a 1 MB/s link with a small buffer the rate is as before. `DownloadWindow.TargetDelay` 100 instead of 75 ms gives 2.97 instead of
  2.31 at 50 ms with 1 % loss, for a longer queue on narrow links.
- A match keeps its quarter rate; nothing of that changed.
