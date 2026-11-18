---
id: E4.3.i
title: Graphics streaming (07:DE47, E15B)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicGraphicsStream.cs; tests/Game.Presentation.Tests/Port/GraphicsStreamTests.cs; tasks/E4-unity-client/E4.3-presentation-port/i-graphics-stream/
owner:
needs: rom
---

# E4.3.i Graphics streaming (07:DE47, E15B)

About 400 instructions that fill the upload queues while the camera scrolls. ROM differential test
on RAM; split if needed.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
