---
id: E4.3.g
title: Objects to OAM (far $01 → 04:8031)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicSpriteOam.cs; tests/Game.Presentation.Tests/Port/SpriteOamTests.cs; tasks/E4-unity-client/E4.3-presentation-port/g-sprites-oam/
owner:
needs: rom
---

# E4.3.g Objects to OAM (far $01 → 04:8031)

323 reachable instructions: the OAM buffer `$0200` from the sprite priority list and the
animation data; `$F4` := 0 as the headless host already does. Split into a second leaf if the
metasprite decoder alone fills the hour. ROM differential test on `$0200-$02FF` and RAM.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
