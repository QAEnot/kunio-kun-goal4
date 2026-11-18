---
id: E1.6.b
title: Decide how Core gets the sound driver flag $07E5 (results screen)
status: done
estimate: 15m
depends: E1.6.a
scope: tasks/E1-core-match/E1.6-results-screen/
owner:
needs: user
---

# E1.6.b Decision: sound driver dependency of the results screen

See `../a-survey/NOTES.md` (options A/B/C). Blocked until the developer chooses; then this leaf
splits the porting work into ≤ 60-minute leaves.

## Decision (2026-11-18)
Option A: port the sound driver into Core (E1.8); the results screen follows in E1.6.c.
