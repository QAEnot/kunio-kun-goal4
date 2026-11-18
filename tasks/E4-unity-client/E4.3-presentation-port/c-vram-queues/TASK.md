---
id: E4.3.c
title: VRAM upload queues and HUD rows (07:EFE5, F340, D61A/D6CF)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicVramUpload.cs; tests/Game.Presentation.Tests/Port/VramUploadTests.cs; tasks/E4-unity-client/E4.3-presentation-port/c-vram-queues/
owner:
needs: rom
---

# E4.3.c VRAM upload queues and HUD rows (07:EFE5, F340, D61A/D6CF)

Port of `EFAD`'s dispatch and of the generic queues `EFE5` (attribute `$0693`, graphics `$06B6`,
palette `$06D9`), `F340` (queues or HUD tiles `$2A2D` and footprints) and `D61A`/`D6CF`. The RAM side
must equal Core's `ClassicVramFlush`. Leave `F0B4` (E4.3.d) and far `$04` (E4.3.j) as calls into
those classes (stubs that throw until they exist). ROM differential test on PPU writes and RAM.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
