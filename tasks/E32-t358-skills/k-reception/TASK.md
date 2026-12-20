---
id: E32.k
title: Investigate missed shots during high-ball reception
status: done
estimate: 45m
depends: E32.j
scope: tests/Game.Core.Tests/Flow/ReceptionTests.cs; tasks/E32-t358-skills/k-reception/
owner:
assignee: codex
needs:
---

# E32.k High-ball reception

## Goal
Identify when B misses during reception and whether a timed shot can connect.

## Context
The developer reports a costly miss in online play, also observed on the original and T358.

## Read first
- ClassicBallContact, ClassicBallCarry, ClassicBallCollision and ClassicPadRouter.
- E32.h and E32.j notes for neighbouring moves.

## Steps
1. Isolate a reception and sweep B offsets with and without a direction.
2. Check contact against the local ROMs. Separate evidence and recommendations in NOTES.md.

## Do not
Change gameplay, distribute ROM data or modify the original inputs.

## Verify
`python scripts/task.py test Game.Core.Tests "ReceptionTests|BallShot|ClassicBallContact|ClassicBallCarry"`

## Done when
- [ ] A hit and a miss are distinguished by ball state and documented with timing.
- [ ] Tests pass and limitations are recorded.
