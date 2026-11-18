---
id: E1.6.a
title: Survey far $2F and split into tasks
status: done
estimate: 60m
depends: 
scope: tasks/E1-core-match/E1.6-results-screen/; tasks/E1-core-match/E1.6-results-screen/a-survey/
owner:
needs: rom
---

# E1.6.a Survey of the results screen

Read 02:BB5D and its 11 handlers (`asm.py list 02 BB5D --data` for the table, then each handler),
classify simulation vs presentation (PPU, OAM, palettes) per handler, note which handlers the
recordings cover, and create leaves ≤ 60 min with disjoint scopes (one new file per handler
group under `src/Game.Core/Screens/Results/`). The victory figures reuse
`ClassicVictoryMotion` (far $2D/$2E) — check whether far $2E is called here too.
