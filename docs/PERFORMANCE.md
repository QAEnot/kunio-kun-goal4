# Windows client performance and local release checks

## Support target

The target is Windows 10 x64, two CPU cores, 4 GB of system RAM and integrated graphics capable of running the Godot Compatibility renderer. Use the x64 build and the matching content pack. This is a minimum **target**. The December 30 reference machine has more RAM and a discrete GPU. A headless run cannot certify an integrated GPU, available RAM under Windows, actual display latency or an audio device.

Reference PC for this pass – Windows 10 Pro build 19045, Xeon E5-2660 v3 at 2.60 GHz (10 cores / 20 logical processors), about 32 GiB of RAM, GTX 650 Ti. Local Godot 4.7.2 .NET and the workspace .NET 8 SDK. Client timing uses the built development project without an editor window. Core and .NET tests use Release. Headless output goes to a texture. Hardware presentation and driver waits are not measured.

## Time budget

One NTSC console frame takes about 16.64 ms. This clock is separate from the 20 or 30 simulation steps per second selected for a match. A slow callback can consume more than one console frame. Limit catch-up to the existing NesClock policy. Do not trade simulation speed, input delay or rollback correctness for better timing numbers.

- The existing Test-GodotClient.ps1 -Perf gate checks for zero measured work samples above 8 ms after warmup. Keep this dedicated test separate from scene transitions and from tests that explicitly introduce network delays. The remaining ~8.64 ms of a console period must also accommodate other nodes, scheduling and presentation.
- For investigation use the following proposed **allocation of the 8 ms work budget** on an ordinary local field callback. Allow 2 ms for input, simulation and waiting for the picture worker, 1 ms for consuming pictures and audio, 4 ms for software colour conversion, art and texture submission, and 1 ms for UI and other work. These are review thresholds, not statements about a GPU or a guaranteed frame rate. Compare per-phase maxima and steady-state distributions. Do not add peaks from unrelated callbacks.
- A 30 Hz match has roughly 33.3 ms per step and a 20 Hz match roughly 50 ms. Use the tighter console period when judging motion. Replayed steps can bunch together, especially after a break. Check clock drops separately from pictures trimmed and gaps between distinct displayed steps.
- For memory, inspect the trend after repeated restarts and check whether retired sessions are collectible. Process peaks, live managed heap and allocations per step measure different things. No fixed client memory cap is implied by 4 GB of system RAM.


## Repeat on one Windows PC

From the repository root with the usual private local pack, Godot installation and SDK, use a fresh PowerShell session. For an isolated import as well, set APPDATA to a new temporary directory for this session. The release script expects a built, imported project. Rebuild whenever the checkout changes.

```powershell
.\scripts\Test-GodotClient.ps1
.\scripts\Test-ReleaseStability.ps1 -Suite Flow
.\scripts\Test-ReleaseStability.ps1 -Suite Network
.\scripts\Test-ReleaseStability.ps1 -Suite Local -Seconds 30
.\scripts\Test-ReleaseStability.ps1 -Suite Local -Seconds 30 -TwoProcessors
```

With no arguments the script runs all three suites with normal affinity. Each scenario starts a new headless client with its own temporary APPDATA directory, log and inherited KUNIO_* options cleared. The script prints the run directory and leaves it for diagnosis. Treat logs and screenshots there like any local match data. It reports the peak resident working set and highest sampled private allocation in MiB, polled every 200 ms. Short spikes in private allocation may be missed. The affinity option limits only the spawned process to the first two available logical processors after launch. These can be SMT siblings. Memory, GPU and host scheduling are unconstrained.

Use Flow to exercise the menu, pause, replay, restart, return, early finish and results paths. It uses a fixed engine delta to cover the paths faster and is unsuitable for measuring presentation. Network uses server and clients on the same PC. Local exercises the same-team field with smooth motion at 20 steps/s in wide mode and 30 in fill mode. The modes and rates vary together, so do not attribute a difference to rate alone. See the [callback profiler](../godot/Scripts/Loop/CallbackProfile.cs) and [step trace](../godot/Scripts/Loop/StepTrace.cs) for the counters.

## Related checks

- The [12-client soak](../tests/Game.Net.Tests/Simulation/TwelveClientSoakTests.cs) used the in-process server with delayed links and virtual time. Thirty restarts and two completed games produced 44,484 server steps and 26,544 matching client hash checks. All 750 tracked objects became collectible. Live managed heap after forced collections stayed near 4.5–4.6 MB. Median first-half room cost shifted +1.43% at 20 and −0.52% at 30 between early and late groups. These figures exclude Godot and native memory.
- The typed motion measurements compare the same data and inputs before and after the change. Median paired savings were 4.23% at 20 and 6.23% at 30 in pack-backed simulation. The separate 60-case complete match test measured 8.326 seconds for 471,018 steps, versus 8.227 before the change. No claim of overall FPS improvement follows.
- The [split effect checks](../godot/Scripts/Net/EffectHistorySmoke.cs) compare audio after confirmation. A successful check covers two separated confirmed misses. It cannot change a sample already heard by the player. The [draft fix](../godot/Scripts/Net/DraftPilot.cs) concerns automated lobby input. A user-facing freeze during a handover has yet to be demonstrated.

## December 30 measurements

One run per configuration, development client before the v0.10.0 version bump. Each local run measured 30 seconds in the same-team field with motion smoothing. Online includes the local host, other clients and scenario automation in the same process. Work is the measured callback duration. The p99 value is the upper edge of a histogram bin. All times are milliseconds. Memory peaks include checkout smoke tests, initialisation and play. The online timing row covers only the first match up to the second kickoff. Its memory figures also include the rematch.

| Scenario | Logical processors | Calls | Work p99 | Work max | Max interval | Steps uploaded | Peak resident MiB | Sampled private MiB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Local 20 wide | 20 | 4,347 | <1.9 | 20.096 | 20.224 | 601/601 | 396.3 | 296.9 |
| Local 30 fill | 20 | 4,348 | <2.2 | 16.000 | 16.074 | 902/902 | 405.9 | 306.6 |
| Local 20 wide | 2 | 4,347 | <2.5 | 14.157 | 15.050 | 601/601 | 401.0 | 306.3 |
| Local 30 fill | 2 | 4,346 | <3.2 | 18.639 | 18.737 | 902/902 | 400.6 | 306.0 |
| Network 20 | 20 | 16,809 | <5.6 | 18.659 | 91.036 | 2,266/2,267 | 427.2 | 317.5 |

All four local runs had zero missing steps, discarded pictures, clock drops, audio drops, refills, underruns or missing DMC samples. Each produced 1,803 console frames. The 30 Hz runs each ended with one additional picture queued. The largest local 20 Hz callback at full affinity included 19.375 ms in the smoke phase. The other three local maxima coincided with changes of 15.940, 10.618 and 14.241 ms respectively in process-wide GC pause time. With two logical processors p99 stayed below 3.2 ms, but individual calls still exceeded 8 ms. Averages alone miss these stalls.

In the network run 113 host checks and 111 spectator checks agreed. One distinct step did not reach a texture, 17 console pictures were trimmed and the clock dropped one tick. At step 4, 88.341 ms of the 91.036 ms interval were outside the callback. That does not establish a cause. The short rematch sample showed all 31 steps. Of 2,264 steps compared, 30 had different predicted output and confirmed requests. The client also reported 18 effect restores. These counts do not measure audible glitches.

The menu and replay path reached 469.3 MiB resident and 362.8 MiB sampled private. It starts with a suite of smoke checks and uses a fixed engine delta. Treat these numbers as observations from individual runs, not a memory requirement for the exported build.

## Dedicated work test

Run `.\scripts\Test-GodotClient.ps1 -Perf` separately. The 60-second run from power-on with autoplay and warmup passed. Of 8,552 measured callbacks, 8,467 came in under 2 ms, 80 under 4 ms in the next bin and five under 8 ms in the last occupied bin. Mean work was 0.58 ms, maximum 6.5 ms, with zero callbacks above 8 ms. The background worker matched all 2,600 checks including 736 in play. This startup test uses a different path from the instrumented field and network cases above. Do not generalise its result to a maximum frame time during play.

## What remains unverified

Repeat on the target hardware with an exported build, a physical display and an audio device before treating the minimum as confirmed. Capture the number of missed presentations, p99 and longest intervals during simultaneous player and camera motion, including entry to play and resumption. Verify the actual installation size of the selected packs separately.
