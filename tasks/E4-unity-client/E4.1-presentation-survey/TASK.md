---
id: E4.1
title: Survey the presentation code and split into tasks
status: todo
estimate: 60m
depends: 
scope: research/notes/PRESENTATION.md; tasks/E4-unity-client/E4.1-presentation-survey/
owner:
needs: rom
---

# E4.1 Presentation survey

## Goal
A note `research/notes/PRESENTATION.md` describing how a frame is produced, and porting leaves
under `tasks/E4-unity-client/E4.3-presentation-port/` (≤ 60 min, disjoint scopes, new files in
`src/Game.Presentation/`).

## What to cover
- NMI handler 07:FBBB (full path FBDF/FC3D): OAM DMA from `$0200`, upload queues (palette buffer
  `$06D9..`, attribute buffer `$0693..`, graphics buffer `$06B6..`), scroll/PPUCTRL from `$4C/$EC..`,
  CHR bank registers (07:EE7D/EE9A from `$05B8..$05BD`), sound driver call (audio is E4.6).
- The leaves that the headless host skips: far $01 (04:8031, sprites → OAM), far $11, 07:DE0B,
  07:DE47 (graphics streaming), 07:F3A5 (HUD), 07:E3D9 (field name tables), far $03 (name-table
  text), the PPU output of the screen loader 07:E828 (`ClassicScreenLoad` ports only its RAM
  effects).
- What runs per frame (NMI, 60 Hz) vs per logic step (every `$05E6` frames, normally 3).
