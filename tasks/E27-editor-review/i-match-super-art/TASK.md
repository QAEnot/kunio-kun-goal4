---
id: E27.i
title: Match draws custom supers' ball art (offline and netplay); net smoke with a custom super
status: done
estimate: 60m
depends: E27.h
scope: src/Game.Presentation/; godot/Scripts/; tests/Game.Presentation.Tests/; tasks/E27-editor-review/i-match-super-art/
owner:
assignee: claude
needs: rom
---

# E27.i Custom super art in the match

Before you start: read `src/Game.Presentation/Modern/SpriteLayer.cs` (the ball, object 12), `BallSprite.cs`, `docs/CONTENT_PACKS.md` §3.6.

## Goal
While a custom super runs (`$050F & $7F` >= $31), the modern view draws the ball from the super's art by the look the script wrote
(`$80`), offline and in netplay (the pack transfer carries super files and art); without art, the ordinary ball.

## Steps
1. Presentation: a per-match map id → super art; SpriteLayer emits art parts for the ball while a custom id runs.
2. Client: art from the registry for the two teams (`KunioSession`), net screens the same.
3. Tests: a custom id draws the art's pixels at the ball's point; classic ids unchanged (existing tests).
4. Net smoke: a room with a team using a custom super.

## Verify
`python scripts/task.py test Game.Presentation.Tests "BallSprite|SpriteLayer|Modern"`; client smoke incl. net.
