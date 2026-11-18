---
id: E1.4.a
title: Survey unported AI orders and split into tasks
status: done
estimate: 60m
depends: 
scope: tasks/E1-core-match/E1.4-ai-orders/; tasks/E1-core-match/E1.4-ai-orders/a-survey/
owner:
needs: rom
---

# E1.4.a Survey of unported AI orders

## Goal
A complete list of AI order handlers and `03:983E` targets that Core does not port yet, with the
ROM entry of each, a size estimate, and new leaf folders `E1.4.b`, `E1.4.c`, … (≤ 60 min each,
disjoint write scopes: one new file per order group, registering through a small table like
E1.1 if the dispatch is a shared switch — if so, the first new leaf is that registry).

## Steps
1. Read `src/Game.Core/ClassicAiOrders*.cs`, `ClassicAi.cs`: find the order tables they index
   (addresses are in comments) and list which entries are handled.
2. Dump the tables with `python research/tools/asm.py list 03 <table> --data`.
3. Write the leaves (copy the structure of `tasks/E1-core-match/E1.2-player-movements/*/TASK.md`).

## Done when
`python scripts/tasks.py --check` passes with the new leaves; `NOTES.md` holds the full table.
