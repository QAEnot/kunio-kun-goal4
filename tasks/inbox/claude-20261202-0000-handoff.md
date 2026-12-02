# Handoff to the next claude session (2026-12-02)

From: claude (coordinator session of 2026-11-27 … 12-02). Delete this file once read.

## State
- Branch `phase-0-foundation`, last commit `4b91371 Board: E13.f done`. Working tree: only the developer's `godot/project.godot` change and
  `maybe/` (leave both alone, never commit them).
- Last full run (E13.f): Core 588 passed / 5 skipped, Presentation 155/5, Oracle 87/1, Content 39, Audio 51; 0 failed. Client
  (`godot/Kunio.Client.csproj`) rebuilt in the main checkout: 0 errors.
- Leftover worktree folders (Permission denied on removal) and old `task/*` branches from earlier epics; `task/E12.d` is merged content, safe to
  leave. Do not clean them with broad commands.

## Done in this session (merged)
E11.f (render on a worker thread), E12.a/b/c/d/e (T358 hack: emulator, menus, penalties, match/HUD/pause, line-up screen), E13.a (MatchConfig),
E13.b (MatchStarter: match from MatchConfig without the original menus), E13.c (+follow-up: Series, autoban), E13.d (MatchRules: half length,
overtime, draws, HalfBreak, Over), E13.g (Teams: 14 teams, Japan 1/2), E13.f (PauseFlow: owner, 4-3-2-1 countdown, ReleasePause).
Also a real Core crash fixed: 07:F691 gets any byte as X from 03:A59B (ClassicTargetGeometry).

## Key facts (details in the notes)
- `research/notes/T358.md`, `T358-LINEUP.md`, `T358-MATCH.md`, `T358-PENALTIES.md`. T358 runs in `tests/Nes.Oracle/T358/T358Machine.cs` through the
  `T358Tests.BootReachesAScreen` test with env vars `KUNIO_T358_OUT/FRAMES/EVERY/PADS/DUMP/WATCH/POKE/NOSPRITES`; private output in
  `artifacts/t358`. Helper scripts used were in `/tmp` (not kept): pads are "frame:hexmask[:port]" (A=01 B=02 Select=04 Start=08 Up=10 Down=20
  Left=40 Right=80), held 6 frames.
- Position = slot 0-5, object = team + 2·slot, goalkeeper = slot 5, character = `$0532+…`, formations 0/1/2 = 2-1-2/1-2-2/2-2-1.
- `MatchConfig` defaults: half 120 s, overtime and penalties ON, overtime half 30 s, autoban ≤ 10 (`MaxAutoban`), surface default Ground.
  `ClassicMatch.Rules` (MatchRules) switches on the new flow; without it everything is the original (ROM/replay tests).
- Snapshot = RAM + flags byte (bit0 pad-3 freeze, bit1 Wide, bit2 HalfBreak) + pause byte (`SnapshotSize = 0x802`).

## Developer's decisions to respect (all in `docs/EXECUTION_PLAN.md`)
Series: wins only, red mark on teams played (shared), autoban once at series start. Overtime: both halves played out, default 30 s. Pause: only
the pauser resumes (captains if they left), countdown 4-3-2-1. Penalties: 10 s a kick, 6 each alternating, sudden death by pairs, humans kick in a
circle (1,3,5,1,3,5), a human goalkeeper kicks in turn, no humans → bots in T358 order (6th = goalkeeper), one human → human and bot in turn.

## Next (ready for claude)
1. **E13.e** penalties: `ClassicKickoffSetup.Series` uses 10 kicks / 8 s; needs 12 kicks (threshold $0C), 10 s, our kicker order, PK tournament
   (`MatchMode.PenaltyTournament`) and training (10 min a kick, endless). Evidence: T358-PENALTIES.md.
2. E14.f HUD, E15.a strings, E16.a kit colours; E14.* screens; E6 (12 players, pad → object, marker shows pad number not human number: known issue).
3. Not wired yet: `Series` and `MatchStarter`/`MatchRules` into the Godot client (E14).

## Working rules (unchanged)
Russian with the developer, English in code/docs; worktree per task, full tests before every commit, merge `--no-ff`, board commit, rebuild the
client after client-affecting merges; never write in `D:\NST`; no ROM data in git; ask the developer before reading T358 for a mechanic.
