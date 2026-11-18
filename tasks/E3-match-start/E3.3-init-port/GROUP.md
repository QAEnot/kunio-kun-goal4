---
id: E3.3
title: Port the match initialisation (leaves from E3.1.a)
depends: E3.1.a
---

# E3.3 Match initialisation port

E3.1.a created routine-level leaves a/b/c/d/g, the inherited-state profile survey e,
and dependent state builder f. See research/notes/MATCH_START.md for the confirmed
normal startup route, exact target boundary, write inventory and unsupported branches.

New implementation files live under src/Game.Core/Start/ and have disjoint tests.
Existing verified condition/field/stats/kickoff routines must be reused. The final
builder wires the E3.2 entry point after the API and initialization profile exist.
The target is pre-step screen 0/sub 0, not active play or completed kickoff setup.
