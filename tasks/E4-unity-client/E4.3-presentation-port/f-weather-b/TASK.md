---
id: E4.3.f
title: Weather particles II (07:DA81, DCB1)
status: todo
estimate: 45m
depends: E4.3.e
scope: src/Game.Presentation/Port/ClassicWeatherParticles.Late.cs; tests/Game.Presentation.Tests/Port/WeatherParticlesLateTests.cs; tasks/E4-unity-client/E4.3-presentation-port/f-weather-b/
owner:
needs: rom
---

# E4.3.f Weather particles II (07:DA81, DCB1)

Effects `$84/$04` and `$05/$06`, as a partial class next to E4.3.e. ROM differential test.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
