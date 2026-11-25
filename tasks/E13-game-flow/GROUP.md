---
id: E13
title: New game flow: match setup, series, overtime, penalties, pause
depends: 
---

# E13. New game flow: match setup, series, overtime, penalties, pause

Milestone M1.5 (Plan of 2026-11-25 (developer's decisions: `docs/EXECUTION_PLAN.md`, "Решения 2026-11-25").).

Engine-independent rules in Core (deterministic; part of the gameplay hash, so netplay lobbies compare them). They
replace the original menus as the way a match starts (the classic menus stay in Core for the oracle tests, hidden
from the player: developer, 2026-11-25).

Evidence:
- T358 (E12);
- the developer's rules for minibattle, overtime and penalties, quoted in each card.

Order: a → b → c, d → e → f.
