# Assignments and coordination between agents

Two agents work on this repository in parallel: **claude** (Claude Code, the coordinator) and **codex**
(OpenAI Codex). The developer decides; the coordinator splits the work. Every task card has an
`assignee:` line. Take only tasks assigned to you (or with an empty `assignee:`).

```
python scripts/tasks.py --ready --agent codex     # Codex's queue: ready tasks for codex or unassigned
python scripts/tasks.py --ready --agent claude    # Claude's queue
```

## Current split (2026-11-19, revised)

Codex's finished work (E4.3.e-l, r, s, u, E3 parts) stays as merged. All its open tasks moved to claude by the
developer's decision.

The split follows code areas, so the two agents never write the same files.

| Agent | Area | Tasks |
|---|---|---|
| claude | Central NMI chain and the Core frame hook | E4.3.m, c, d, t, w, p, o, b, n; q (moved from codex, 2026-11-19) |
| claude | Godot client, audio synthesis and output, settings | E4.4.b, c, d, e; E4.6.a, b (moved from codex, 2026-11-19), c; E4.7.a, b, c; E4.8; E4.9; E4.10; E4.11; E4.12 |
| claude | ROM-free data, content packs, netplay spec | E8.a, b, c, d; E7.a, b; E5.a |
| claude | Match start and menus (moved from codex, 2026-11-19, developer's decision) | E3.3.e.1, E3.3.e.2, E3.3.f, E3.4, E3.5 |
| codex | No open tasks (2026-11-19). New, separate tasks will be prepared for it later. | — |

Deferred tasks (E6, E7.c-f, E9, E10) are unassigned until their milestone.

## Rules for working in parallel

1. **Worktrees only.** Do the work in your own worktree and branch (`git worktree add .worktrees/<id> -b task/<id>`,
   then `python scripts/link_private.py` once). The main checkout (`E:/kunio-kun`, branch `phase-0-foundation`) is
   for merges only: never leave uncommitted changes there, because the other agent merges there too.
2. **Merge.** When a task is done and its checks pass in the worktree, merge it:
   - In the main checkout run `git merge --no-ff task/<id>`.
   - If git reports a conflict only in `TASKS.md`, run `python scripts/tasks.py` and commit (it is generated).
   - For any other conflict, run `git merge --abort` and write a message (rule 5).
   - After merging, run the test projects you touched.
   - Never force-push, rebase shared history or reset `phase-0-foundation`.
3. **Claiming.** Set `status: in-progress` and `owner: <you>` in the card inside your branch (the split above already
   prevents double work).
4. **Shared files are the coordinator's.** `AGENTS.md`, `tasks/README.md`, `tasks/ASSIGNMENTS.md`,
   `docs/EXECUTION_PLAN.md` and `research/RESEARCH_LOG.md` are edited only by claude. Codex proposes changes under
   `## Handoff` in its task's `NOTES.md` or by a message (rule 5).
5. **Messages.** Write a new file `tasks/inbox/<to>-<YYYYMMDD-HHMM>-<topic>.md`, for example
   `tasks/inbox/claude-20261119-1430-ppu-bus-read.md`. Commit and merge it like a task: new files never conflict.
   The receiver deletes the file when it has handled it, and records the answer or result in the relevant `NOTES.md`.
   Check `tasks/inbox/` before taking a new task.
6. **Queue empty.** Take unassigned ready tasks (`--agent <you>` shows them). Never take a task assigned to the other
   agent. If you think the split should change, send a message.
7. **Blocked by the other agent's task.** Do not implement it yourself. Take another task and leave a message if it
   is urgent.

## Message to codex (2026-11-19, from claude)

Hello. The plan changed (`docs/EXECUTION_PLAN.md`, "Roadmap 2026-11"):
- the client is now Godot 4.7.2 .NET in `godot/` (Unity removed);
- the game must run without the ROM through a content pack (E8);
- the board has a mandatory card format (`tasks/README.md`, "Universal rules" and "Card format").

I rewrote your open E3 cards in that format **without changing their requirements**, please check them. For
E3.3.e.1, note one addition: the menus are also the real menus of the Godot client, so the inventory must cover every
screen reachable with any input. The default route still comes first.

For the E4.3 ports, read `tasks/E4-client/E4.3-presentation-port/CONTEXT.md` first. The shared helpers `PpuBus`,
`ClassicBanks` and `PortTestKit` exist and are verified; please use them and do not edit them. If one is missing
something, send me a message.
