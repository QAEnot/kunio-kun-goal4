# E22.s Startup and first offline match

## Scope and evidence

- [x] Record findings, limits and next steps.
- [x] Document runtime requirements and stack in [the Russian guide](../../../docs/SYSTEM_REQUIREMENTS.ru.md).
- Documentation only. Temporary probes and source snapshots stayed in ignored artifacts. No release, runtime, ROM or user preference edits in the change.
- Windows 10 Pro, Xeon E5-2660 v3 at 2.60 GHz (20 logical CPUs), 32 GB RAM, GeForce GTX 650 Ti, NVIDIA 456.71, OpenGL 3.3 Compatibility, Godot 4.7.2 .NET. Hidden launches with graphics enabled. No forced eviction of filesystem or driver caches, reboot or first-install control. Measurements are indicative for this machine.
- Packaged release 0.5.2 at f0fb5a8 predates the HUD and transitions. ZIP 193.26 MiB, expanded 392.44 MiB, game folder 299.05 MiB, both servers and supporting files about 93.3 MiB. Checked project references, release layout and deployment options. The guide's resource budgets are estimates. No low-end hardware, Linux, WAN or 12-player load test.

## Executables

Timed process creation through exit for `game/Kunio.exe --log-file <log> --quit-after 10 -- --no-redirect` with the packaged data on E. This excludes redirection to another installed version and includes teardown. Sampled process CPU and peak working set at 40 ms intervals.

| Run | Wall s | CPU s | Peak MiB |
| --- | ---: | ---: | ---: |
| E first | 57.215 | 2.14 | 186.7 |
| E second | 1.973 | 1.28 | 184.4 |
| E third | 1.578 | 1.33 | 183.7 |

Three runs of a temporary local copy on C took 2.083, 2.141 and 1.544 s. Copying warmed files and the next E runs were also fast. No causal inference about drive choice. The anomalous run spent very little CPU relative to elapsed time. The executable test ended before a match.

Launched the Windows server twice with `host`, a temporary key, a loopback-only allowlist, a free UDP port, the packaged classic pack and no update or admin service. Timed the listening log line with a polling loop. Each local `probe` was welcomed with matching gameplay hash. Stopped the test server after each run.

| Run | Listening s | Open room MiB | Idle CPU ms per 4 s | Peak with one probe MiB |
| --- | ---: | ---: | ---: | ---: |
| First | 6.987 | 70.8 | 93.75 | 72.6 |
| Second | 1.180 | 69.6 | 187.50 | 73.2 |

## Project probes

Built temporary Debug snapshots using the workspace SDK and `dotnet build godot/Kunio.Client.csproj`. Launched Godot with `--path <snapshot>/godot -- --pack <release>/game/packs/classic --mods <release>/game/mods`. Isolated profile, no mods, Russian, referee enabled, VSync on, Classic, configured window 1920 × 1080 (effective 1440 × 1080 in 12a4824). Attached FlowPilot after the normal pack load, one local player against CPU. Ran through intro, menus, weather, versus, locker room, then 240 host callbacks on the field. The pilot waits for intro frame 400. The animated versus sequence itself lasted 15.35–15.41 s. No normal smoke harness, fixed FPS, screenshots or power-on fast-forward. Engine timestamps exclude the project build and editor startup. Diagnostic printing can perturb frame times.

One slow first f0fb5a8 run reached RomPicker._Ready at 61.134 s, ApplyWindow completed at 62.157 s, the boot view at 63.099 s and menu readiness at 64.248 s (pack load 255 ms). The initial diagnostic timeout counted from engine start and interrupted this run before kickoff. Increased the guard and excluded it from the table. Six baseline passes and five experimental passes then completed.

Times below in ms from Godot Time.GetTicksUsec. Boot is entry to RomPicker._Ready, menu is return from LoadPack, pack is ModSet.Load and UsePack. VS and field measure the first MatchRunner._Process with work over 100 µs, ignoring ticks with no console frame due. Setup measures field _Ready entry through AddChild(audio), separate from field work. Wait includes WaitFrame, input and step submission inside the loop. Gap is the maximum interval between pilot callbacks from the locker room through the initial field sample. Do not add these overlapping quantities.

| Build and run | Boot | Menu | Pack | VS | Setup | Field | Wait | Gap |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| f0fb5a8 2 | 1568 | 1862 | 112 | 64.3 | 22.5 | 60.6 | 59.7 | 67.0 |
| f0fb5a8 3 | 1256 | 1541 | 112 | 76.3 | 23.3 | 60.5 | 59.6 | 66.7 |
| f0fb5a8 4 | 1070 | 1352 | 112 | 64.2 | 23.0 | 60.4 | 59.5 | 72.8 |
| 12a4824 2 | 1347 | 1724 | 110 | 63.3 | 93.5 | 96.6 | 94.1 | 107.4 |
| 12a4824 3 | 1552 | 1839 | 110 | 73.1 | 41.1 | 80.0 | 78.0 | 88.2 |
| 12a4824 4 | 1073 | 1370 | 115 | 61.5 | 40.6 | 66.3 | 64.8 | 74.4 |
| Immediate 1 | 1087 | 1380 | 112 | 50.9 | 37.8 | 13.7 | 12.9 | 48.3 |
| Immediate 2 | 1050 | 1345 | 112 | 99.8 | 39.0 | 15.1 | 13.7 | 53.4 |
| Delayed 1 | 1155 | 1449 | 111 | 62.2 | 32.2 | 19.3 | 18.5 | 47.1 |
| Delayed 2 | 1043 | 1334 | 111 | 63.0 | 25.4 | 13.6 | 12.9 | 38.5 |
| Delayed 3 | 1059 | 1371 | 121 | 61.1 | 25.5 | 13.6 | 12.9 | 46.3 |

- In 12a4824 baseline, field upload took 0.44–0.52 ms and measured GC pause delta was zero during that first frame. Field work p95 was 3.67–3.74 ms over ticks 61–244 with work above 100 µs. Peak process working set was 226.3–236.6 MiB. This short sample only covers kickoff.
- In baseline runs 3 and 4, ObserveOffline took 10–11 ms across revisions. ClientText.Hud including Hud.WarmUp took 18.7–18.8 ms during 12a4824 setup, previously absent in Classic. The first field work spike already existed before that change. Build, layout and transition differences preclude attributing the entire delta to HUD.
- MatchRunner only invokes the existing 2600-step PpuFrameSource warm-up on PowerOn. WeatherView and LockerRoomView use a prepared state. SmokePerf skips the first second, so it misses this hitch.
- Temporary 12a4824 experiment started a below-normal background thread on entering versus, either immediately or after 1500 ms. Ran a separate PpuFrameSource with cloned initial RAM, classic view, match rules, default HUD labels, font glyphs and 90 neutral Step/DropQueued pairs. No real input, archive or changes to the live match. Immediate warming took 1288–1354 ms and coincided with a slow VS frame in one run. Delayed warming took 906–934 ms. Total process CPU grew from about 9.8 to 11.1–11.3 s with the delay. The result supports a first-use cost. The relative contributions of JIT and data initialization remain unknown.

## Team selection

Two out of three 12a4824 baseline passes showed a 270 or 363 ms gap immediately on team selection. No gap over 33 ms there in the three f0fb5a8 passes. Ran eight additional short 12a4824 trials through MatchSettings, alternating SceneTransition.Install and window width, keeping Classic and the same pilot. All completed.

| Window | Layer enabled, ms | Layer disabled, ms |
| --- | --- | --- |
| 1440 × 1080 | 99.7, 98.9 | 76.2, 65.0 |
| 1920 × 1080 | 71.6, ≤33 | 65.8, 54.9 |

The long interval was mostly between the first pilot sighting of TeamSelect and entry to its first UiScreenView._Process. Input plus redraw took about 1 ms, GC pause counters stayed flat. The first measured transition draw took about 11 ms at intro. Both window widths and both layer settings can exhibit the gap. Small samples and variation leave the exact cause open.

## Handoff

1. Capture a slow launch with OS file I/O, image load, runtime, scheduling and GPU events. Correlate with boot markers and the actual version launcher. Repeat the first match on an exported diagnostic client. The slow project run predates entry into the boot scene, which limits what its loader can cover.
2. Trial cancellable one-time preparation during versus. Bound CPU, skip it on early exit, isolate all mutable state and verify identical inputs, hashes and recordings. Profile first VS, HUD and referee initialization separately. Verify 4:3 and wide, local and network paths, low-end CPU and frame pacing.
3. Add engine frame-end and render timestamps around MainMenu → TeamSelect. Retest a full room under load before publishing minimum specs.
