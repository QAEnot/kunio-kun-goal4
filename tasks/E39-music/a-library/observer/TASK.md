---
id: E39.a.1
title: Observe sound requests for an independent effects mix
status: done
estimate: 10m
depends: E38.a
scope: src/Game.Core/Sound/ClassicSoundDriver.cs
owner:
assignee: codex
needs:
---

## Goal
Expose the requested ID and music flag on the existing optional audio sink.
## Context
An NSF replaces music, including its drums. They share hardware channels with effects.
## Read first
ClassicSoundDriver.Entry8006 and Init80B0.
## Steps
1. Observe the request and driver music byte after Entry8006.
## Do not
Change RAM, writes, update order or match rules.
## Verify
python scripts/task.py test Game.Core.Tests "ClassicSoundDriverTests|SoundDriverTraceTests"
## Done when
- [ ] Existing oracle checks pass.
