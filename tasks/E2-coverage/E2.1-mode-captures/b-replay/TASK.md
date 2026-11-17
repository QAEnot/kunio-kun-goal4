---
id: E2.1.b
title: Replay the new captures in the event test
status: todo
estimate: 45m
depends: E2.1.a
scope: tests/Game.Core.Tests/MesenModeCaptureTests.cs; tasks/E2-coverage/E2.1-mode-captures/b-replay/
owner:
needs: rom
---

# E2.1.b Replay the mode captures

Add a test (copy the structure of `MesenMatchStepTests.EventCapturesFollowTheCoreSchedule`,
in a new file) that replays the E2.1.a captures step by step with the recorded leaf effects and
reports the frontier: the first divergence or unported routine per capture. Every finding
becomes a proposed leaf in `NOTES.md` (with the routine, configuration and step).
