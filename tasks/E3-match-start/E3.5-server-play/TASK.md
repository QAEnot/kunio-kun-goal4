---
id: E3.5
title: Server command: play a headless match from options
status: todo
estimate: 45m
depends: E3.3.f
scope: src/Game.Server/Program.cs; tests/Game.Core.Tests/ServerPlayTests.cs; tasks/E3-match-start/E3.5-server-play/
owner: 
assignee: claude
needs: rom
---

# E3.5 Server command: play a headless match from options

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`research/notes/MATCH_START.md`, `research/notes/MATCH_OPTIONS.md`, `tasks/E3-match-start/GROUP.md` and the
`NOTES.md` of every finished E3 leaf you depend on. Addresses are source banks (`05:929B` = bank 05).

## Goal
`Kunio.Game.Server play <rom.nes> --team0 N --team1 N --mode M --humans H --seed S [--steps N] --out match.knrp` creates a match with `NewMatch`, plays it headless, writes a `ClassicReplay` and prints the final score. This is the end-to-end check of E1 + E3 without Mesen.

## Context
`src/Game.Server/Program.cs` has the `replay` command (read it). `ClassicReplay.Record(rom, sha, start, pads)` records; `Verify` replays. The BCD score is `$052E + team` (`ClassicBallBounds.cs`). The match is over when `$58 = 3` and `$59 = $0A` (results screen, see `HeadlessMatchRunTests.DefaultSeedsReachTheResultsScreen`).

## Read first
- `src/Game.Server/Program.cs`, `src/Game.Core/ClassicReplay.cs`, `src/Game.Core/ClassicMatchOptions.cs`
- `tests/Game.Core.Tests/HeadlessMatchRunTests.cs` (seeded pads and the end condition)

## Steps
1. Parse the arguments (all required except `--steps`, default 24000); invalid values → message and exit code 2.
2. Pads: humans 0 → four zero bytes every step; humans > 0 → a seeded generator exactly like `HeadlessMatchRunTests`
   (copy its algorithm and cite it).
3. Run until the end condition or `--steps`; record the pads; write the replay; print `score <team0>-<team1>` (BCD → decimal),
   steps and final hash. `NotSupportedException` → print it, exit code 1.
4. `ServerPlayTests.cs`: run the `play` logic (refactor it into a static method callable from the test) for one supported
   option set; then `ClassicReplay.Verify` must return −1 (no mismatch) and the hash must equal the printed one.

## Do not
- Do not change Core; only the server program and its test.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~ServerPlayTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
git diff --check
```

## Done when
- [ ] `NOTES.md`: evidence (ROM addresses, capture names), changed files, supported and unsupported paths, test
      commands with results (numbers), follow-ups.
- [ ] Private ROM, snapshots and traces stay git-ignored; nothing from them is committed.
- [ ] `status: done`, `owner:` empty, committed as `E3.5: <summary>` after the checks pass.
