---
id: E3.2
title: MatchOptions model and ClassicMatch.NewMatch
status: done
estimate: 60m
depends: E3.1
scope: src/Game.Core/ClassicMatchOptions.cs; src/Game.Core/ClassicMatch.cs; tests/Game.Core.Tests/ClassicMatchOptionsTests.cs; tasks/E3-match-start/E3.2-options-api/
owner:
needs: rom
---

# E3.2 Options model and the new-match entry point

A `ClassicMatchOptions` type (teams, mode, weather, ground, …, validated against the option map)
and `ClassicMatch.NewMatch(rom, options)` that produces the RAM state the ROM has at the first
kickoff step, using the routines ported by E3.3. Until E3.3 is complete, the method may throw for
unported parts — but never fabricate values that the ROM computes.
