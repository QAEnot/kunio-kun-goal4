---
id: E3.4
title: Reference captures from power-on to the first kickoff entry (Mesen)
status: todo
estimate: 60m
depends: E3.1.a
scope: research/mesen/start_capture.lua; research/mesen/start_scenarios.lua; scripts/Invoke-StartCapture.ps1; tests/Game.Core.Tests/Start/StartCaptureTests.cs; tasks/E3-match-start/E3.4-start-capture/
owner: 
assignee: claude
needs: rom, mesen
---

# E3.4 Reference captures from power-on to the first kickoff entry (Mesen)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`research/notes/MATCH_START.md`, `research/notes/MATCH_OPTIONS.md`, `tasks/E3-match-start/GROUP.md` and the
`NOTES.md` of every finished E3 leaf you depend on. Addresses are source banks (`05:929B` = bank 05).

## Goal
Private Mesen captures of the RAM at the first `$58 = 0, $59 = 0` step after power-on with scripted menu input, for at least four option sets (default, other teams, rain, two humans), and a test that compares `ClassicMatch.NewMatch(options)` with them byte by byte (except interrupt-domain bytes).

## Context
These are the acceptance references for E3.3.e.2 and E3.3.f. Existing capture tooling to reuse: `research/mesen/capture.lua` (start-state format `kunio-capture-start/1`, see `tests/Nes.Oracle/CaptureStart.cs`), `scripts/Invoke-B5EventCapture.ps1` and `research/mesen/b5_capture.lua` (scripted input, savestates). The menus' controls are described in `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`. The scenario input scripts are your own data (not ROM data) and are committed; the captures are private.

## Read first
- `research/mesen/capture.lua`, `research/mesen/b5_capture.lua`, `scripts/Invoke-B5EventCapture.ps1`
- `tests/Nes.Oracle/CaptureStart.cs`, `tests/Game.Core.Tests/MesenMatchStepTests.cs` (`IsInterruptDomain`)
- `research/notes/MATCH_START.md`, `research/notes/MATCH_OPTIONS.md`

## Steps
1. `research/mesen/start_scenarios.lua`: a table of scenarios; each is a list of `{frame, pad1, pad2}` button presses
   from power-on (names `default`, `other-teams`, `rain`, `two-humans`, …) and the expected options (teams, mode, rain,
   humans) for the test.
2. `research/mesen/start_capture.lua`: power-on (no savestate), inject the scenario's input every frame, and at the first
   execution of 07:C478 with `$58 = 0` and `$59 = 0` write `research/traces/start/<scenario>.start.txt` in the
   `kunio-capture-start/1` format (copy the writer of `capture.lua`), then stop.
3. `scripts/Invoke-StartCapture.ps1 -Mesen <exe> -Scenario <name>`: like `Invoke-B5EventCapture.ps1` (Mesen build and ROM
   hash checks, `--testRunner`, timeout, meta file with hashes).
4. `tests/Game.Core.Tests/Start/StartCaptureTests.cs`: `NewMatchMatchesCapturedStarts` loads each capture (skip when the
   folder is absent), builds the options from the scenario table (a small C# copy of the expected options, or parse the
   Lua table), calls `NewMatch`; while it throws `NotSupportedException`, the test is skipped with that message; once it
   returns, all bytes except `IsInterruptDomain` must match.
5. Capture at least the four scenarios; run each twice and check the two files are identical (determinism of the capture).

## Do not
- Do not commit anything under `research/traces/`.
- Do not change `capture.lua` or the B5 scripts (copy what you need).

## Verify
```
# PowerShell
./scripts/Invoke-StartCapture.ps1 -Mesen Mesen2/Mesen.exe -Scenario default
# Git Bash
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~StartCaptureTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
git diff --check
```

## Done when
- [ ] Four or more scenarios captured, each twice with identical results (hashes in `NOTES.md`).
- [ ] The test runs (skipped with the `NewMatch` message until E3.3.f).
- [ ] `NOTES.md`: evidence (ROM addresses, capture names), changed files, supported and unsupported paths, test
      commands with results (numbers), follow-ups.
- [ ] Private ROM, snapshots and traces stay git-ignored; nothing from them is committed.
- [ ] `status: done`, `owner:` empty, committed as `E3.4: <summary>` after the checks pass.
