---
id: E4.3.h
title: Sprite flicker, background bank, HUD buffer (far $11, 07:DE0B, 07:F3A5)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicSpriteFlicker.cs; src/Game.Presentation/Port/ClassicBackgroundBank.cs; src/Game.Presentation/Port/ClassicHudBuffer.cs; tests/Game.Presentation.Tests/Port/SpriteMiscTests.cs; tasks/E4-unity-client/E4.3-presentation-port/h-sprite-misc/
owner:
needs: rom
---

# E4.3.h Sprite flicker, background bank, HUD buffer (far $11, 07:DE0B, 07:F3A5)

far `$11` (03:BF23, 97 instructions), `DE0B` (26), `F3A5` (35). ROM differential tests on RAM.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
