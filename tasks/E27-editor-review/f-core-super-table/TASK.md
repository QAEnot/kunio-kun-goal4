---
id: E27.f
title: Core per-match super table (chain, physics, timer, script by id from the table; classic byte-equal)
status: todo
estimate: 90m
depends: E27.e
scope: src/Game.Core/; tests/Game.Core.Tests/; tasks/E27-editor-review/f-core-super-table/
owner:
assignee: claude
needs: rom
---

# E27.f Core per-match super table

## Goal
Core reads a super's chain, subtype physics, timer and script from a per-match table (classic rows from the ROM, custom rows after
$30), as the TeamRecord does for teams; every existing ROM-equality and trace test passes unchanged. Steps from E27.e's inventory.
