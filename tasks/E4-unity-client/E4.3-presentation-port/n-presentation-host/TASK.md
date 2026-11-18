---
id: E4.3.n
title: ClassicPresentation: step host decorator and per-frame NMI
status: todo
estimate: 60m
depends: E4.3.b, E4.3.c, E4.3.d, E4.3.e, E4.3.f, E4.3.g, E4.3.h, E4.3.i, E4.3.j, E4.3.k, E4.3.l, E4.3.m
scope: src/Game.Presentation/Port/ClassicPresentation.cs; tests/Game.Presentation.Tests/Port/ClassicPresentationTests.cs; tasks/E4-unity-client/E4.3-presentation-port/n-presentation-host/
owner:
needs: rom
---

# E4.3.n ClassicPresentation: step host decorator and per-frame NMI

A decorator over `IClassicStepHost` that runs the ported presentation leaves in `Execute` and the
NMI port per frame through the hook of E4.3.m; produces a rendered frame per NMI. Acceptance: a
headless match (seed 12345) renders every frame to the results screen without exceptions; a frame
of a recorded capture equals the Mesen screen (with E4.2.c's dumps).

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
