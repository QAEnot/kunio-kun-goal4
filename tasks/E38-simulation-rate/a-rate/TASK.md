---
id: E38.a
title: Choose 20, 30 or 60 Hz for match simulation
status: done
estimate: 60m
depends:
assignee: codex
scope: src/; tests/; godot/; data/text/; docs/NETPLAY.md; tasks/E38-simulation-rate/
owner:
needs:
---

## Goal
Add a saved match rate setting with 20, 30 and 60 Hz options.

## Context
The fixed NTSC clock drives presentation and audio. The normal field step lasts three frames.

## Read first
ClassicMatchStep.cs, ClassicMotionIntegrator.cs, ClassicMatch.cs, MatchConfig.cs and docs/NETPLAY.md.

## Steps
1. Keep the original default and implement deterministic match timing.
2. Connect settings and shared match rules.
3. Check timing, save/load, network play and the classic regression.

## Do not
Do not change the NTSC clock, render cap or original ROM.

## Verify
Run python scripts/task.py test Game.Core.Tests "SimulationRate|SimulationVersion|MatchConfig|MatchStarter" and targeted network tests. Expect all to pass.

## Done when
- [x] The menu offers three rates and tests cover the selected cadence.
- [x] NOTES.md records results and limits.
