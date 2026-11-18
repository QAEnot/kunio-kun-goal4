---
id: E4.3.k
title: Field setup text and menu footprints (far $03 → 03:A995, far $04 → 01:B0B9)
status: todo
estimate: 60m
depends: E4.3.c
scope: src/Game.Presentation/Port/ClassicSetupText.cs; src/Game.Presentation/Port/ClassicFootprints.cs; tests/Game.Presentation.Tests/Port/SetupTextTests.cs; tasks/E4-unity-client/E4.3-presentation-port/k-setup-text/
owner:
needs: rom
---

# E4.3.k Field setup text and menu footprints (far $03 → 03:A995, far $04 → 01:B0B9)

03:A995 (199 instructions, name-table text into the queues) and 01:B0B9 (159, the `EFAD` path for
`$59 = 5/8/$0A` with `$05E8 ≠ 0`). ROM differential tests.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
