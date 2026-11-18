---
id: E4.3.d
title: Match frame-0 uploads (07:F0B4, F166, E170)
status: todo
estimate: 60m
depends: E4.3.c
scope: src/Game.Presentation/Port/ClassicFieldRefresh.cs; tests/Game.Presentation.Tests/Port/FieldRefreshTests.cs; tasks/E4-unity-client/E4.3-presentation-port/d-field-refresh/
owner:
needs: rom
---

# E4.3.d Match frame-0 uploads (07:F0B4, F166, E170)

`F0B4`: tile refresh `F166` (`$05AB` bit 7 / goal flag `$05F5`) and the status bar `E170`
(`$05F8`). ROM differential test on PPU writes and RAM.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
