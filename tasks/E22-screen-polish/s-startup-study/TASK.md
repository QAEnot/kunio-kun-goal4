---
id: E22.s
title: Measure cold launch and first match, document runtime requirements and stack
status: done
estimate: 55m
depends: E22.r
scope: docs/SYSTEM_REQUIREMENTS.ru.md; tasks/E22-screen-polish/s-startup-study/; artifacts/
owner:
assignee: codex
needs:
---

# E22.s Startup measurements

## Goal
Investigate slow application startup and first match on the developer's hardware, both project and executable. Describe the client and server requirements and implementation stack.

## Context
The developer reported pauses on 2026-12-20. The archived release predates E22.r.

## Read first
- E22 GROUP.md, docs/BUILD.md, deploy/README.md, godot/Scripts/Boot/RomPicker.cs and Loop/MatchRunner.cs.

## Steps
1. Compare fresh processes without running the usual smoke warm-up first. Measure scene changes and initial match frames.
2. Check shipped sizes, deployment settings, renderer, frameworks and runtime dependencies.
3. Document evidence, estimates, limitations and proposed fixes.

## Do not
- Change production gameplay, the user's configuration, existing release binaries or original game data.

## Verify
- Run the launch probes and `python scripts/tasks.py --check`. Check the report against local artifacts and logs.

## Done when
- [ ] Findings and proposed next actions recorded.
- [ ] Requirements and implementation stack documented.
