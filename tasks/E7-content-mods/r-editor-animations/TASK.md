---
id: E7.r
title: Team editor: characters' animations and states (T358 sprite records, the real renderer)
status: done
estimate: 90m
depends: E7.k, E7.v
scope: godot/Scripts/TeamEditor/; src/Game.Presentation/; tests/Game.Presentation.Tests/; tasks/E7-content-mods/r-editor-animations/
owner:
assignee: claude
needs: rom
---

# E7.r Team editor: characters' animations and states

Before you start: read `research/notes/T358-SPRITES.md`, `tasks/E7-content-mods/k-editor-view/NOTES.md`.

## Goal
The editor shows a selected character in every animation and state the match uses (run, kick, head, fall, keeper …) with the
team's kit, drawn by the same code as the match (T358 sprite image), frame by frame and animated.

## Done when
- [x] Every state of a character viewable; smoke passes.
