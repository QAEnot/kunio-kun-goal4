---
id: E32
title: Character skills as in T358
depends: E12, E7
---

# E32. Character skills as in T358 (developer, 2026-12-18)

The developer: "По навыкам наша игра должна повторять хак Т358"; after that the separate check of the shot from the ball
(stand on the ball, A+B, then B or A; every character) should be moot. Also: a simple document that describes every skill.

Registry and the T358 differences: `research/notes/T358-SKILLS.md`. Skills stay the roster byte 3 (`$04F1`), T358's values
equal the original's, so packs do not change. Editor flags: E7.y.

Developer, same day: the skill rules are a **game setting "Original / Hack (T358)", default Hack**, like the supers (E23):
general settings, the host's value in netplay (`MatchConfig`), a dedicated-server option. Core takes a `T358Skills` switch
(pattern `T358Supers`), on by the setting. The classic flow (original menus, no `MatchRules`) keeps the original's, as E23.

Leaves: a static -> b machine probe -> c Core skill check -> d Core moves + shot from the ball -> f setting and netplay; e document after E7.y.
