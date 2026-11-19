---
id: E3.3.e.1
title: Inventory and split missing native startup menu paths
status: todo
estimate: 60m
depends: 
scope: tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/
owner:
needs: rom, mesen
---

Read root AGENTS.md, tasks/README.md, parent NOTES.md and MATCH_START.md.

Trace the full menu-only route from RESET through screen1/title C25D and
screen2 sub0..3, including 02:AE49/AC4B clears, 05:8640/86B3 defaults,
05:B3D8/BB47 initial reset, opponent confirmation and final menu entry.
For each missing routine identify existing reusable ports, ROM ranges, scratch,
NMI waits, inputs, and a complete-call oracle boundary. Create disjoint <=60m
native port leaves under this folder. Record the exact dependency graph and
update the profile-acceptance handoff; do not substitute an interpreter,
snapshot template or unexplained zero RAM for native startup semantics.
Deliver an actionable port inventory, evidence anchors and tests/check commands.

Finish with NOTES.md, evidence, unresolved questions and verification results.
Run python scripts/tasks.py --check and git diff --check; commit only passing work.
