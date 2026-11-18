---
id: E4.3.j
title: Field name tables after a screen change (07:E3D9, E481..E5A1)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicFieldNameTables.cs; tests/Game.Presentation.Tests/Port/FieldNameTablesTests.cs; tasks/E4-unity-client/E4.3-presentation-port/j-name-tables/
owner:
needs: rom
---

# E4.3.j Field name tables after a screen change (07:E3D9, E481..E5A1)

Direct `$2006/$2007` writes with rendering off, `$4C` bit 2, scratch `$1C..$20/$2C/$2D`. ROM
differential test on PPU writes and RAM.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
