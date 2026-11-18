---
id: E4.3.l
title: PPU output of the screen loader (07:E828, E8E6)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicScreenLoaderPpu.cs; tests/Game.Presentation.Tests/Port/ScreenLoaderPpuTests.cs; tasks/E4-unity-client/E4.3-presentation-port/l-screen-loader/
owner:
needs: rom
---

# E4.3.l PPU output of the screen loader (07:E828, E8E6)

`ClassicScreenLoad` (Core) ports only the RAM effects. Port the PPU side: name tables decompressed
from CHR (`E8E6`), `$A000` mirroring, `$2001`. ROM differential test on PPU writes.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
