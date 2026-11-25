# E3.4 notes

## Files
- `research/mesen/start_scenarios.lua` (new): four menu routes as event-driven actions (screen $58, sub $59 & $7F,
  state $05C9 → press for one step; optional `till`/`value` to repeat until a RAM byte matches). Our own input data.
- `research/mesen/start_capture.lua` (new): power-on (no savestate), the route's driver at every 07:C478, power-on RAM
  read at the first executed instruction, snapshot at the first C478 with $58 = 0 and $59 = 0 in
  `kunio-capture-start/1` plus `poweron_ram=`, `steps=`, `scenario=`.
- `scripts/Invoke-StartCapture.ps1` (new): Mesen build / ROM hash checks, `--testRunner`, meta file.
- `tests/Game.Core.Tests/Start/StartRoutes.cs` (new): parser of the scenario file and the same driver in C#.
- `tests/Game.Core.Tests/Start/StartCaptureTests.cs` (new): `RouteMatchesRom`, `OracleRouteMatchesCapture`,
  `NativeRouteMatchesCapture`, `NewMatchMatchesCapturedStarts`.
- `tests/Game.Core.Tests/Start/MainLoopOracle.cs`: pads 1 and 2 from a RAM-aware function, waits 930D/ACFC (menus 4
  and D wait for the NMI to take a VRAM queue), `OracleHost` public with the written-address set.

## Captures (private, research/traces/start/, Mesen 2.1.1+137ae7ce, ROM sha256 39dac1bf…)
| scenario | steps | frame | options at the boundary | start.txt sha256 (run 1 = run 2) |
| --- | --- | --- | --- | --- |
| default | 239 | 449 | teams 00/C1, $57 = 81, one player | 199f3802fad711c947dff1cf51b57386c15d77e48b5a1528eb60d9497a93c32c |
| other-teams | 241 | 451 | teams 00/C3 | 1fe57f944946adb036d5356a4969a3c33b59234d7a28d2172240a30379d3e5bd |
| rain | 235 | 443 | $57 = 21, teams 00/8B, rain $0494 = 02 (options menu) | ce19e72557a65754487a7970e922f28db76dcc9d446b742e6b9e3c77c8a042d3 |
| two-humans | 267 | 513 | $57 = 41, $5D = 2, teams 00/0B | bdb7febd190c54f3d09f72513c33ba528fc9bb2c9859ee0c1ce9fd2b4f79cf7e |
Each captured twice: identical files.

## Findings
- Menu 1 entry 3 is not reachable with the pad (05:85AA moves the cursor between 0, 1, 2); the options screen
  (sub 6) comes through menu 5, so "rain" uses entry 2 ($57 bit 5, the match follows sub 6 directly).
- Menu 5 with $57 bit 5 and one player: pad 1 drives the second cursor after the first is confirmed (05:8B80).
- Versus (two players): menu 4 waits for each team's confirmation (both pads A).
- The ROM oracle (NMIs at the waits only) equals Mesen (NMIs at real vblank) at the boundary on every non-NMI
  byte, for all four routes and with the same step counts.

## Tests
- `RouteMatchesRom`: 4 routes × 3 random power-on images, every main-loop step equal between ROM oracle and Core.
- `OracleRouteMatchesCapture`: oracle from the captured power-on RAM = capture (0 differing non-NMI bytes; steps
  239/241/235/267 equal).
- `NativeRouteMatchesCapture`: Core with the presentation leaves run by the ROM = capture (0 bytes); Core with the
  headless host differs in 9–11 bytes ($1E..$3B scratch, $44, $05E3), all written by those leaves (125–126 bytes
  over the route).
- `NewMatchMatchesCapturedStarts`: skipped ("NewMatch requires the verified startup profile…") until E3.3.f.
- Full solution: Core 472 passed / 9 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Commands
`./scripts/Invoke-StartCapture.ps1 -Mesen Mesen2/Mesen.exe -Scenario <name> [-Suffix -run2]`

## Follow-ups
- E3.3.e.2: classify the boundary bytes (presentation-written scratch/$05E3 vs inherited state) with these tests.
- E3.3.f: `NewMatch` from options = power-on profile + a route generated from the options.
