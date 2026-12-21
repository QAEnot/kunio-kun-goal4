---
id: E36.d
title: Distinguish the two teams on the classic career pitch
status: done
estimate: 30m
depends: E36.c
scope: tasks/E36-career/d-field-kits/; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Ui/Screens/CareerView.cs
owner:
assignee: codex
needs:
---

# E36.d Classic career field kits

## Goal
Give Japan and its opponent distinct kits on the field in both halves.

## Context
The developer reported identical kits on 2026-12-21. Career starts a fresh frame source for each half.

## Read first
E36.c and E20.h NOTES, MatchRunner.OpenMatch, CareerView.Smoke, KitPick and SpritePalettes.

## Steps
1. Use the existing side defaults for the career field and keep the original sprite fallback distinguishable.
2. Share setup with the career smoke and check actual frame colours in both halves.

## Do not
Keep simulation, saves, minibattle and network play unchanged. No assets in git.

## Verify
Run `python scripts/task.py test Game.Presentation.Tests "KitPick|MatchKits|KitTests"`,
`python scripts/task.py test Game.Core.Tests ClassicCareer` and `powershell -File scripts/Test-GodotClient.ps1`. All must pass.

## Done when
- [ ] Team kits differ for both halves, including keepers.
- [ ] Client smoke and focused tests pass and NOTES.md records the evidence.
