---
id: E27.j
title: Super preview kicker faces the goal (mirrored like the match)
status: done
estimate: 20m
depends: E27.i
scope: godot/Scripts/TeamEditor/; research/notes/T358-SPRITES.md; tasks/E27-editor-review/j-preview-facing/
owner:
assignee: claude
needs: rom
---

# E27.j Super preview: kicker facing

## Goal
The developer (2026-12-15): the kicker sprite in the super preview faces the wrong way. The kick frames (movement $09) are drawn as
stored, facing left, while the ball flies right to the goal. Draw the kicker mirrored in X as the match does for a player facing
right (piece at -dx-8, tile flipped: pixel offset u -> -u-1 from the anchor).

## Verify
Client build; Movie Maker capture of the supers tab: the kicker faces the goal in both views.
