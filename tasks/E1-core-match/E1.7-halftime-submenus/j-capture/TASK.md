---
id: E1.7.j
title: Mesen capture of each half-time sub-menu
status: in-progress
estimate: 45m
depends: E1.7.b
scope: research/mesen/b5_capture.lua; scripts/Invoke-B5EventCapture.ps1; tasks/E1-core-match/E1.7-halftime-submenus/j-capture/
owner:
needs: mesen
---

# E1.7.j Mesen capture of each half-time sub-menu

Record one Mesen trace per sub-menu (private, git-ignored) and replay it through the hybrid host. Mesen2 must be restored first.

## Blocked
Mesen2 was deleted from the main checkout (2026-11-17, see tasks/README.md); restore the pinned build first.
