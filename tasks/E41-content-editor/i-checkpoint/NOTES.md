# E41.i Checkpoint and v0.7.0

The baseline is 34b106b (E41.h), prior to any production or test edits. A separate merge 3d33e44 landed in the main checkout during testing. The candidate includes 3d33e44.

## Evidence

- dotnet test Kunio.sln -c Release produced 8 TRX files in artifacts/E41i-checkpoint/checks. 2,074 passed out of 2,168, 87 skipped, 7 failed. All 244 Content and 60 Audio tests passed.
- Repeated each failed method individually using the same Release assemblies with --no-build --no-restore. See artifacts/E41i-checkpoint/rechecks. Five failures repeated. The delayed link test (both parameter sets) and server admin test passed when isolated. The reason for those two timeouts remains unconfirmed.
- The Hard bot match hits an unsupported far call after Normal and Medium. A seeded set-piece scenario and the bot goal scenario do not reach their expected events. The reconnect scenario releases the slot but does not log the expected half-time wait. The capacity test assumes no fallback to watching, contrary to docs/UPDATES.md section 5 and SpectatorTests.

## Stabilization

After the initial report the developer requested fixes and publication of the latest build.

- Hard AI failed at 03:9ABA. The listing at 03:9ABC uses absolute indexed addressing starting at $002D. The three INYs wrap Y while the effective address can reach $012C, still below the emulated stack. Four differential cases cover the page crossing, wrap and angle boundaries. A no-match case bounds the search. Simulation 11 records the behavioral change even though the reference match hash is unchanged.
- In the reconnect case the classic kickoff waited for the disconnected pad owner through steps 1302..6090. The server now confirms a single pass on the same cadence as the CPU at 04:B850 and leaves the predicted input neutral. The original five-minute test checks the pass and resumed progress. Multi-human lineups retain their controller logic.
- Adjusted three test setups. Full-room rejection requires zero spectator slots. Set pieces use four-step input holds as in CornerGuardTests. Goal scenarios select original rules with seed 0 and hack rules with seed 1. The previous hack run with seed 0 had no goal in its two minutes. No timeouts extended.
- Windows export validates the process exit, log, files and runtime. Test-ClientExport accepted the complete fixture and rejected all eight defective exports. The packaging script checks pack verification and version lookup.

## Verification on the integration candidate

Release suite with project scheduling serialized (-m:1), all eight projects, 2,094 passed, zero failed, 87 skipped out of 2,181. Skips by group were 66 T358 probes, nine Core probes or optional scenarios, four live Mednafen cases, seven Presentation capture or research checks and one Mesen trace. The delayed link (both modes) and admin CLI checks passed again during the Presentation run with their original deadlines.

- Godot headless flow reached Results after both breaks. Stadium PNG, layers, archive collision and reload, gallery NSF preview and ZIP soundtrack checks passed with a local NSF.
- Netplay loopback passed 148 hash comparisons, spectator, disconnect, held break, resume and audio comparison. Twelve-player tests use simulated peers.
- Two 60-second headless editor matches with the same NSF at 20 steps/s. Ordinary stadium averaged 1.00 ms per Godot frame. A local fixture with 64 objects and 47 animations averaged 3.11 ms. NES clock drops were 8 and 7 respectively, all before 280 ms. Both had zero audio drops, underruns or missing DMC. These are local runs with different weather and concurrent tests. They do not measure display latency or speaker output.
- Release QA logs stay in artifacts/release-0.7.0 outside git. Build the public bundle from the merge commit, verify the extracted components and compare the published archive digest. User mods, personal NSF and test stadiums stay local.
