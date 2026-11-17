---
id: E2.2
title: Survey demo mode (07:C4DB)
status: todo
estimate: 45m
depends: 
scope: research/notes/DEMO_MODE.md; tasks/E2-coverage/E2.2-demo-mode/
owner:
needs: rom
---

# E2.2 Demo mode

`ClassicMatchStep.MatchScreen` throws for `$058B` negative (demo mode, 07:C4DB). Read 07:C4DB and
what sets `$058B`; decide whether the offline MVP needs it (title-screen attract demo) and, if so,
create porting leaves (≤ 60 min, disjoint scopes) as sub-folders of this task (`E2.2.1`, …); findings go to `research/notes/DEMO_MODE.md`.
