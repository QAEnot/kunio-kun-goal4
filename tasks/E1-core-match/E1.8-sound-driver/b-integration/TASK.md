---
id: E1.8.b
title: Run the driver once per NMI in the match loop; verify $07xx against recordings
status: done
estimate: 60m
depends: E1.8.a
scope: src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicMatchStep.cs; tests/Game.Core.Tests/MesenMatchStepTests.cs; tests/Game.Core.Tests/MesenModeCaptureTests.cs; tests/Game.Core.Tests/Sound/SoundDriverTraceTests.cs; tasks/E1-core-match/E1.8-sound-driver/b-integration/
owner:
needs: rom
---

# E1.8.b Integration

Count NMIs between recorded logic-step boundaries, call the driver that many times (normally once),
expose the APU output from `ClassicMatch`, and make the replay tests compare $0700..$07E6 instead of
treating it as interrupt domain.
