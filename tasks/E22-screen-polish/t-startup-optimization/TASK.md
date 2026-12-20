---
id: E22.t
title: Reduce boot work and first offline match hitches
status: done
estimate: 55m
depends: E22.s
scope: godot/; docs/SYSTEM_REQUIREMENTS.ru.md; tasks/E22-screen-polish/t-startup-optimization/; artifacts/
owner:
assignee: codex
needs:
---

# E22.t Startup optimization

## Goal
Reduce first offline match, menu and startup latency on the paths measured in E22.s.

## Context
The developer requested optimization following the profiling report. The initial prototype used 90 steps during versus.

## Read first
- E22.s NOTES.md, RomPicker, UiScreenView, MatchRunner and PpuFrameSource.

## Steps
1. Defer unnecessary boot work and avoid repeated reads of the same settings.
2. Run bounded warm-up on private state with cancellation and no waits on the game thread.
3. Measure again and document results and limitations.

## Do not
- Change game timing, input, server or replay data, ROM or the installed release.

## Verify
- Run a graphical launch and first-match comparison, filtered presentation tests and Godot smoke.

## Done when
- [ ] First field frame work reduced and client behavior checked.
- [ ] Findings, limitations and follow-up recorded.
