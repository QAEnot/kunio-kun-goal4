---
id: E25.t
title: Field tiles garbled after a goal sometimes (drawing only)
status: todo
estimate: 60m
depends:
scope: godot/Scripts/Video/; src/Game.Presentation/; tests/Game.Presentation.Tests/; tasks/E25-review-fixes/t-goal-field-tiles/
owner:
assignee: claude
needs:
---

# E25.t Field tiles garbled after a goal sometimes

## Goal
Find and fix why some field tiles are drawn wrong after a goal (developer's review 2026-12-15; drawing only, the match is fine).
Start by reproducing: a match with goals in the wide/fill view with T358 stadium art (E22.c GOAL! band), screenshots after each goal.

## Done when
- [ ] Cause found with evidence; fixed; a test or smoke shot; `NOTES.md`.
