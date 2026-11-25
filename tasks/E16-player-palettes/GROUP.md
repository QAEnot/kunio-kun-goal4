---
id: E16
title: Player colours: 7-8 colours per kit, foundation for customization
depends: 
---

# E16. Player colours: 7-8 colours per kit, foundation for customization

Milestone M1.5 (Plan of 2026-11-25 (developer's decisions: `docs/EXECUTION_PLAN.md`, "Решения 2026-11-25").).

The NES gives a sprite 3 colours plus transparency, from 4 sprite palettes. The developer wants 7-8 colours for
players later. The current colours stay unchanged for now; the foundation is laid:
- a kit model;
- a renderer that takes RGB colours per object;
- an art format that allows more than 3 colours.

Order: a → b.
