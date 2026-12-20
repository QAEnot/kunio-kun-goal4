---
id: E37.a
title: Plan and prioritise defensive work for online play
status: done
estimate: 20m
depends:
scope: tasks/E37-security/
owner:
assignee: codex
needs:
---

# E37.a Plan and prioritise defensive work for online play

## Goal
Record the requested security epic and its verification plan.

## Context
The developer requested tracking after the 2026-12-20 review.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `tasks/README.md`, `tasks/ASSIGNMENTS.md`, `tasks/TEMPLATE.md` and `docs/UPDATES.md` §8.

## Steps
1. Record the current boundaries and priorities.
2. Create scoped cards, arrange dependencies and verify the generated board.

## Do not
Leave runtime behaviour and release policy unchanged.

## Verify
```
python scripts/tasks.py --check
python scripts/tasks.py --ready --agent claude
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [x] All agreed topics have a follow-up and a verification path.
- [x] Board checks pass and implementation work remains open.
- [x] Record evidence, open questions and verification in `NOTES.md`.
