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

Short path: `python scripts/task.py start <id>` does steps 2-3 (worktree, private files, claim) and prints what to
read; `python scripts/task.py finish <id> -m "<summary>" --test <Project>[:<filter>]` does steps 6-7 and the
merge (tests, card done, `tasks/NOW.md` and `TASKS.md` regenerated, commit, merge into the main checkout's branch,
worktree and branch removed, client rebuilt and smoke-tested when `src/` or `godot/` changed). It stops at the first
failure and never resets or force-deletes. `python scripts/task.py clean` removes leftover empty worktree folders and
merged `task/*` branches. The steps below describe what the script does.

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

## Universal rules (every task, every model)

These rules apply even when a card does not repeat them. Breaking one of them can destroy other
people's work, so when in doubt, stop and write the question into `NOTES.md` instead of guessing.

1. **Write only inside your scope.** The `scope:` line lists every path you may create or change
   (plus your own task folder). Everything else is read-only for you, including files that "obviously
   need a small fix". Put such fixes under `## Handoff` in your `NOTES.md`.
2. **Never delete or rewrite files you did not create in this task**, never run `git reset --hard`,
   `git clean`, `git checkout -- <path>`, `git push --force`, or a recursive delete outside your
   worktree. Never modify the ROM. Never commit anything from `research/roms/`, `research/traces/`,
   `Kunio-kun_source/`, `Mesen2/`, `Godot4/`, `.tools/`, `artifacts/`.
3. **No invented values.** Every number, address, table or formula in game code comes from the ROM
   (listing in `Kunio-kun_source/`, bytes via `research/tools/asm.py`) or from a Mesen capture. If you
   cannot find evidence, the code must throw `NotSupportedException` for that case and `NOTES.md` must
   say what is missing. A guessed value is worse than an exception.
4. **Integer only in game code.** `src/Game.Core` and `src/Game.Presentation` ban `float`, `double`,
   `decimal`, `Math`, `Random`, wall-clock time (the build fails if you use them). Keep the original's
   operation order and 8-bit wrap-around (`(byte)` casts, `& 0xFF`).
5. **Tests decide.** Run the exact commands in the card's `## Verify` section. All must pass, and the
   whole test project you touched must still pass. Commit only with `&&` after the test command. If
   a test you did not write fails, do not "fix" it: stop and report.
6. **One task = one commit series on your branch** with messages `<id>: <summary>`.
7. **Language:** code, comments, `NOTES.md`, commit messages in English; talk to the developer in Russian.

## Card format (mandatory for every new leaf)

A leaf `TASK.md` has the front matter (see `scripts/tasks.py`) and these sections, in this order and
with these exact headings (`python scripts/tasks.py --check` warns when one is missing):

| Heading | Content |
|---|---|
| `## Goal` | One to three sentences: what exists when the task is done. |
| `## Context` | Why it is needed, what already exists (classes, files, notes) and how it is used later. |
| `## Read first` | Exact files, sections and ROM routines to read before writing code. |
| `## Steps` | Numbered, concrete steps: file names, class and method signatures, algorithms or ROM addresses, test names. |
| `## Do not` | What the task must not touch or do (common mistakes for this task). |
| `## Verify` | Exact commands to run and the expected result (numbers when known). |
| `## Done when` | A checklist the agent ticks in `NOTES.md` before setting `status: done`. |

`tasks/TEMPLATE.md` is a copy-paste skeleton. Survey tasks ("split into leaves") create new leaves
in this format; a leaf is at most 60 minutes of work and its scope must not overlap with another open
leaf that can run in parallel (`--check` reports overlaps).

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
