# Nekketsu Soccer League — Project Instructions

## Project Goal

Create a mechanically faithful PC remake of the NES game *Kunio-kun no Nekketsu Soccer League*, using C# and Godot (4.7 .NET).

The remake must preserve the original NES gameplay mechanics as accurately as possible while supporting:

- Online multiplayer with up to 12 human players (6 vs 6).
- Dedicated authoritative servers.
- Listen-server hosting.
- AI-controlled players.
- Custom teams, players and special shots.
- Data-driven mod support.
- Offline gameplay.

## Core Principles

1. **Accuracy before modernization.** Do not invent gameplay formulas when they can be recovered from the original ROM.
2. **Evidence-based reverse engineering.** Document confirmed findings separately from hypotheses.
3. **Deterministic simulation.** Use fixed-step updates and preserve original integer arithmetic, overflow behavior, lookup tables and operation order where necessary.
4. **Engine independence.** Game.Core, Game.Presentation, Game.Audio and Game.Net must not depend on the engine (Godot).
5. **Server authority.** Clients submit inputs; the server validates inputs and owns the authoritative match state.
6. **Data-driven content.** Teams, players and abilities must be configurable without changing the core simulation.
7. **Regression testing.** Compare recovered algorithms against emulator reference traces.
8. **Incremental implementation.** Build small, verifiable components before expanding functionality.

## Technology

- C# / .NET
- Godot 4.7 .NET (`godot/`, minimum Windows 10) for the window, audio output, UI and input
- Mesen for NES debugging
- Python for ROM analysis tools
- Git for version control

## Initial Research

The supplied ROM is the Japanese NES release. Its format, mapper, bank layout and interrupt vectors must be independently verified by analysis tools before relying on them.

First objectives:

1. Parse and validate the iNES/NES 2.0 header.
2. Calculate SHA-256 and document the ROM layout.
3. Build a mapper-aware PRG bank inspection tool.
4. Identify reset, NMI and IRQ handlers.
5. Establish a documented memory map.
6. Investigate player and ball positions.
7. Reconstruct movement and ball physics.
8. Implement verified behavior in Game.Core.

## Important Constraints

- Do not modify the original ROM.
- Do not commit ROM data or extracted assets to the git repository. The classic content pack is built locally
  from the developer's ROM by a tool (epic E8) and distributed separately, non-commercially, among fans
  (developer's decision, 2026-11-19).
- Do not assume memory addresses or algorithms without evidence.
- Keep research tools separate from production game code.
- Write unit tests for verified mechanics.
- Maintain a research log with findings, evidence and unresolved questions.

## Working Style

Before major changes, propose a short implementation plan.

After completing each task, report:
- Files created or changed.
- Findings confirmed.
- Hypotheses requiring verification.
- Tests executed and their results.
- Recommended next task.

Communicate with the developer in Russian. Use English for code identifiers and technical documentation where appropriate.

## Session start (read in this order, nothing more until needed)

1. `tasks/NOW.md`: focus, open questions, recent merges, ready tasks (generated tail).
2. `docs/DECISIONS.md`: the developer's decisions, one line each with a link to the full text.
3. The card you take, its `GROUP.md`/`CONTEXT.md` (`python scripts/task.py start <id>` prints the paths).

Do not read `TASKS.md` whole (about 15k tokens): use `python scripts/tasks.py --ready --agent <you>` or grep it.
Lifecycle: `python scripts/task.py start <id>` → work → `python scripts/task.py finish <id> -m "<summary>" --test
<Project>:<filter>` (tests, commit, merge, cleanup, client rebuild and smoke). Quiet tests: `python scripts/task.py
test <Project> "<Name>|<Name>"`. Reports to the developer: about 15 lines, details in the task's `NOTES.md`.

## Task board

Work is organised as small tasks in `tasks/` (board: `TASKS.md`, generated). Every agent follows
`tasks/README.md` ("Working on a task", "Universal rules", "Card format"). New tasks use `tasks/TEMPLATE.md`.

Several agents (claude, codex) work in parallel. **Read `tasks/ASSIGNMENTS.md` before taking a task**: take only
tasks whose `assignee:` is you or empty (`python scripts/tasks.py --ready --agent <you>`), work in a worktree, and
check `tasks/inbox/` for messages.
