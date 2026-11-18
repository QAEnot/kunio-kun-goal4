---
id: E4.3.e
title: Weather particles I (07:D993, D891, DB78)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicWeatherParticles.cs; tests/Game.Presentation.Tests/Port/WeatherParticlesTests.cs; tasks/E4-unity-client/E4.3-presentation-port/e-weather-a/
owner:
needs: rom
---

# E4.3.e Weather particles I (07:D993, D891, DB78)

Effects `$81/$01`, `$82/$02`, `$83/$03` of `$0466`: initialisation from `$45/$46`, animation of
`$0100..$0140`, OAM writes if any (answer the open question in PRESENTATION.md). ROM differential test
on RAM (and OAM).

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
