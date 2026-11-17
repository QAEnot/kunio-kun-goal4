---
id: E1.7.a
title: Survey half-time sub-menus and split into tasks
status: todo
estimate: 60m
depends: 
scope: tasks/E1-core-match/E1.7-halftime-submenus/; tasks/E1-core-match/E1.7-halftime-submenus/a-survey/
owner:
needs: rom
---

# E1.7.a Survey of the half-time sub-menus

Read the handlers of far $12 (`asm.py list 05 8055 --data`: table 05:805A, one handler per
sub-screen) for $59 = 7, 8, 9, $0A, $0B, $0D, $0F, and 05:92CD. For each: what it changes
(formation `$0530`, players `$0532+`, conditions `$05D5`, …), which shared menu helpers of
05:80DF..8338 it uses (already ported privately in `ClassicHalfTimeMenu` — the first leaf may
need to make them reusable), and the NMI dependency of 92CD. Create leaves ≤ 60 min with
disjoint scopes (one new file per sub-menu under `src/Game.Core/Screens/HalfTime/`), plus a
Mesen capture leaf (needs: mesen) that records each sub-menu once for replay verification.
