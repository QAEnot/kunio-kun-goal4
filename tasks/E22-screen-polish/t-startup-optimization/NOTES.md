# E22.t Startup optimization

## Changes

- [x] Reduce first offline kickoff work without touching simulation, game rules, recording or networking.
- [x] Record comparisons and follow-up. Updated the [Russian guide](../../../docs/SYSTEM_REQUIREMENTS.ru.md).
- Boot.tscn and RomPicker create the two developer file pickers only on request. The main thread resolves paths, starts pack parsing before applying the window settings, then constructs the menu. A completed task is consumed on the main thread. If the read is still pending, SceneTransition covers the gap with its built-in animation and the boot controls, ResetKey and SettingsOverlay wait for completion. An invalid pack follows the existing error path. No persistent cache of packs or user preferences.
- SettingsStore, PadBindings, UiScreenView and MatchRunner read a single settings snapshot for video and controls when opening a screen. Rebinding and first-run defaults remain available. The optional `--startup-log` identifies engine entry, menu initialization, delay before processing, match setup, first nonempty frame and warm-up outcome.
- MatchRunner and KickoffWarmup start a below-normal background thread once the first offline presentation has shown 90 frames. The 24 synchronous neutral steps exercise kickoff code with a separate PpuFrameSource, copied RAM, cloned team overrides, separate controls, rules and a private localized HUD from ClientText. Pack images are read-only. No scene objects, referee, audio output, live input or mutable session state are accessed by the worker. Cancellation is checked between steps. A skipped presentation, exit or reset does not wait for the worker. After the first field opens the process skips further warm-ups. The debug label and native title update at most four times a second and GC counters are only read in the performance smoke.

## Measurements

Used the E22.s machine, release pack and flow. Built temporary graphical probes from fc81087 and this worktree using the local SDK. Each used a fresh process, isolated settings, VSync on, no mods, referee enabled and 1920 × 1080 configured (1440 × 1080 in Classic). Attached FlowPilot after content was applied instead of running the smoke suite before profiling. Timed entry to RomPicker._Ready, enabled boot menu, TeamSelect readiness through first process, match setup through audio attachment and the first nonempty frame. The final column is the largest interval over 33 ms between pilot callbacks from locker room through the first 240 field ticks. All values in ms. The interval overlaps other measurements.

| Build | Boot entry | Menu ready | Menu work | Team select | VS frame | Field setup | Field frame | Gap |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Baseline 4:3 slow | 59407 | 60647 | 1239 | 21.5 | 86.9 | 69.5 | 99.0 | 107.6 |
| Baseline 4:3 repeat | 1032 | 1326 | 294 | 16.6 | 63.7 | 42.1 | 69.1 | 77.2 |
| Baseline 16:9 | 1026 | 1337 | 311 | 19.8 | 57.2 | 41.4 | 69.3 | 80.0 |
| Optimized 4:3 first | 953 | 1124 | 171 | 20.7 | 71.2 | 29.9 | 20.8 | 44.7 |
| Optimized 4:3 repeat | 950 | 1124 | 175 | 20.2 | 71.8 | 30.1 | 15.1 | 44.2 |
| Optimized 16:9 | 961 | 1134 | 172 | 22.7 | 71.8 | 30.4 | 16.0 | 47.6 |
| Optimized Fill | 947 | 1118 | 171 | 22.1 | 89.1 | 32.8 | 45.2 | 56.1 |

The first baseline launch spent roughly 59 s before the boot callback, including over 25 s before OpenGL appeared in the log. During part of this run Windows reported queues of 1–5 operations on E, including periods below 1 MB/s of reads. Another build also accessed this disk. No isolated cold-cache comparison or attribution of this delay to a specific component. No recurrence of E22.s's very long team selection gaps on either side of this comparison. The earlier 90-step prototype cost about 0.9 s of background time. The 24-step run took about 0.45–0.58 s. Skipping versus early can bypass this benefit.

## Verification

- 14 graphical passes to the field completed, including 3 baseline, 7 intermediate and 4 final probes. Scratch projects and trace files remained in ignored artifacts. Cleaned up the separate probe profile.
- Standard Godot headless Classic flow passed through two locker-room screens and results. The transition overlay covered 46 frames and cleared at results. The new kickoff smoke compared a fixed-seed run during warm-up with a clean replay after it, checked original RAM and exercised cancellation before the first step.
- Exported a self-contained local Windows preview to ignored `artifacts/E22t/kunio-startup` and copied the release's classic pack beside it. No release manifests, installer, publishing or replacement of 0.5.2. Four startup runs with `--quit-after 75 -- --startup-log --no-redirect` exited cleanly. The missing pack and a separate invalid manifest both disabled Play. Two valid starts reported (scene, setup, finish) of (900, 140, 39) and (898, 138, 31) ms. Engine timestamps exclude OS process creation.
- Exported Windows EXE, 16:9 fixed-FPS smoke passed from intro through both halves and results. The transition cleared, 52 frames covered. This smoke preloads client code, so frame times are excluded from the comparison.
- Local Classic netplay smoke passed 152 matching state checks, 3040 audio comparisons with no differences, spectator, break and resume. This is a regression check only. No changes to the network runner.
- Board and whitespace checks passed. Finish runs filtered HudTests, ModernViewTests, Waiting, FillCanvas and FillView and the standard post-merge client smoke.

## Handoff

The first VS frame and Fill still exceeded the frame budget. Profile the VS rendering path separately, then test on a low-end dual-core machine and with a quick skip. Capture a system trace on genuinely cold starts without concurrent builds. Measure drive queue, image load, graphics initialization and .NET startup before considering any changes to deployment. The in-game transition cannot run before Godot initializes.
