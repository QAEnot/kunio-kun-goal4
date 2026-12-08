# Assignments and coordination between agents

Two agents work on this repository in parallel: **claude** (Claude Code, the coordinator) and **codex**
(OpenAI Codex). The developer decides; the coordinator splits the work. Every task card has an
`assignee:` line. Take only tasks assigned to you (or with an empty `assignee:`).

```
python scripts/tasks.py --ready --agent codex     # Codex's queue: ready tasks for codex or unassigned
python scripts/tasks.py --ready --agent claude    # Claude's queue
```

## Current split (2026-12-08)

claude does all open work (Core, presentation, client, content, netplay) and coordinates. codex has no open tasks;
its finished work (E4.3.e-l, r, s, u, E3 parts) stays as merged. New cards get `assignee: claude` unless the developer
says otherwise. The current focus and queue are in `tasks/NOW.md`.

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
