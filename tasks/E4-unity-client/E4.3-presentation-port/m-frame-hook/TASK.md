---
id: E4.3.m
title: Core frame hook for every NMI
status: todo
estimate: 45m
depends: 
scope: src/Game.Core/Sound/ClassicNmi.cs; src/Game.Core/Screens/ClassicVramFlush.cs; src/Game.Core/ClassicMatchStep.cs; tests/Game.Core.Tests/FrameHookTests.cs; tasks/E4-unity-client/E4.3-presentation-port/m-frame-hook/
owner:
needs: 
---

# E4.3.m Core frame hook for every NMI

The renderer must see every frame: the `$05E6` frames between steps and the full-NMI waits inside
a step (22 call sites of `ClassicNmi.Frame` / `ClassicVramFlush.Run`). Add an optional per-frame
callback (a `ClassicNmi`-scoped sink taking the RAM before the frame's NMI work), called once per
NMI in original order; the in-step flush must notify before it clears the queue heads. No
behaviour change without a sink (exposing the sink on `ClassicMatch` belongs to E3.2/E3.3.f, which own that file): the full Core suite and the replays must stay identical.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
