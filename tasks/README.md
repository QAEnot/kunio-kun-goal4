# Task system

The whole remaining scope is split into epics → groups → leaf tasks. Every leaf is a folder with a
`TASK.md` that is enough to start working without the conversation history: goal, context, the ROM
addresses or files to read, what to write, how to verify, and what not to touch. A leaf is at most
about one hour of agent work; anything larger is split further (or starts with a survey leaf that
splits it).

The board in the repository root, [TASKS.md](../TASKS.md), is generated from these files:

```
python scripts/tasks.py           # regenerate TASKS.md
python scripts/tasks.py --check   # validate ids, dependencies, estimates, write-scope overlaps
python scripts/tasks.py --ready   # free leaves whose dependencies are done
```

## Layout

```
tasks/
  README.md                 this file (process rules)
  E1-core-match/            epic folder
    GROUP.md                front matter (id, title, depends) + overview of the epic
    CONTEXT.md              shared read-only knowledge for all tasks of the epic
    E1.2-player-movements/  group folder with its own GROUP.md
      a-80F9-812E-817F/     leaf folder
        TASK.md             the task card (front matter + brief)
        NOTES.md            created by the agent: findings, evidence, open questions
```

Front matter keys are documented at the top of `scripts/tasks.py`. A group's status is derived
from its leaves; only `TASK.md` files carry `status` and `owner`.

## Working on a task (agents)

1. **Pick** a leaf from `python scripts/tasks.py --ready` (or the one you were given). Read its
   `TASK.md`, the group `GROUP.md` and the epic `CONTEXT.md`. Read `AGENTS.md` in the root: the
   project rules (no ROM bytes in the repo, evidence before assumptions, tests for verified mechanics,
   Russian with the developer, English in code and technical docs) apply to every task.
2. **Claim** it: in your branch set `status: in-progress` and `owner: <your name>` in that `TASK.md`.
3. **Isolate**: work in your own branch `task/<id>` and git worktree, inside the repository folder:
   `git worktree add .worktrees/<id> -b task/<id>` (`.worktrees/` is git-ignored). In a fresh worktree
   run `python scripts/link_private.py` once: it hard-links the ROM and the traces (files only).
   **Never create junctions or symlinks to the main checkout's private folders** and never point a
   recursive delete at them: removing a worktree through such a link deleted the main checkout's
   `Kunio-kun_source/`, `.tools/` and `Mesen2/` once (2026-11-17). Use those folders by absolute path
   from the main checkout instead (`research/tools/asm.py` finds the listings itself; run tests with
   the main checkout's SDK, see below).
4. **Stay inside the write scope** (`scope:` in the front matter). You may read anything. If the
   task needs a change outside its scope, do not make it: describe it under "Handoff" in your
   `NOTES.md` (or as a new task folder proposal) and finish what is in scope.
5. **Do not edit shared files**: `TASKS.md` (generated), `research/RESEARCH_LOG.md`,
   `docs/EXECUTION_PLAN.md`, `research/notes/*` of other topics. Put findings in your task's
   `NOTES.md`; the integrator folds them into the research log.
6. **Verify** exactly as the card says (usually a ROM differential test with the oracle and the
   event-capture replay). Never commit with failing tests; chain `git commit` with `&&` after the test
   command.
7. **Finish**: set `status: done`, clear `owner`, write `NOTES.md` (files changed, confirmed findings,
   hypotheses, tests and their results, follow-ups). Commit only files in your scope plus your task
   folder. Message: `<id>: <summary>` and the attribution lines the session asks for.
8. If a leaf turns out larger than an hour, stop at a consistent point, mark it `blocked`, and add
   child leaves (`<id>.1`, `<id>.2`, … as sub-folders with their own `TASK.md`) that split the rest.

## Integration (coordinator)

The coordinator (the developer or one designated agent) merges finished `task/*` branches into the
working branch one at a time, runs the full test suite, folds `NOTES.md` into
`research/RESEARCH_LOG.md`, regenerates `TASKS.md` and commits. Parallel agents never merge each
other's branches.

## Commands that every task uses

```
# tests (Git Bash; the system dotnet has no SDK)
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)   # main checkout
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests --filter "FullyQualifiedName~<name>"

# reading the original code and tables (private inputs, read-only)
python research/tools/asm.py list 06 84A8           # routine until RTS
python research/tools/asm.py list 06 8ABC --data    # with .byte/.word rows
python research/tools/asm.py bytes 06 8ABC 16       # ROM bytes of source bank 06
```

When `Kunio-kun_source/` is absent, `asm.py list` disassembles the ROM bytes linearly instead
(addresses and operands only, no labels or data detection).

Source banks: `00`..`06` are the 16 KiB banks at `$8000-$BFFF` (bank N = 8 KiB banks 2N, 2N+1 for
the oracle's `SubroutineRunner.Call(..., r6, r7)`); `07` is the fixed bank at `$C000-$FFFF`.
