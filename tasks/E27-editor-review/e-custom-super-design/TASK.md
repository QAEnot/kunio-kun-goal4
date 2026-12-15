---
id: E27.e
title: Custom super format and plan (phases with own values, own ball graphics) - design
status: done
estimate: 60m
depends: E27.d
scope: docs/CONTENT_PACKS.md; research/notes/SHOT_DATA.md; tasks/E27-editor-review/
owner:
assignee: claude
needs: rom
---

# E27.e Custom super format (design)

## Goal
Developer's answer 2026-12-15: a new super is fully own. Write CONTENT_PACKS.md §3.6 v2: a super file (phases: speed scale, vertical
speed, timer / distance, touch-down wait, next; ball frame script; ball graphics sheet and its colour limits; name RU/EN), id space
after $30 per match, what stays a Core rule (SHOT_DATA.md §2: subtype classes, $10 rebound, ids 0-2), value ranges (bytes as the ROM),
how the match draws own ball frames, gameplay vs presentation hash. Survey every Core read of the chain/physics/timer/script tables
(04:BD4A-BD69, BE08, T358 `$8400/$8500/$8580`) for E27.f. Refine the cards f-i from the survey.

## Done when
- [ ] §3.6 v2, the read inventory in SHOT_DATA.md, cards f-i refined, open points for the developer listed in NOTES.md.
