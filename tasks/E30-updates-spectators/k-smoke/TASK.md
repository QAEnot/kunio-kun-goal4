---
id: E30.k
title: "Smoke: an old-version bot declines and watches, another accepts and stages the update"
status: done
estimate: 60m
depends: E30.d, E30.h, E30.i, E30.j, E30.l
scope: tests/Game.Net.Tests/; scripts/; tasks/E30-updates-spectators/k-smoke/
owner:
needs:
---

# E30.k Smoke: an old-version bot declines and watches, another accepts and stages the update

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A scripted run: a server of version B with `--update`, a bot of version A declines (watches as info or full spectator), a second accepts, downloads, verifies and stages; a spectator moves to the list when it may.

## Context
Closes E30.

## Read first
- The existing net smokes (bots), docs/UPDATES.md.

## Steps
1. Two builds differing in game version (a test-only override), the server with a package dir.
2. Assertions on roles, the staged folder SHA-256, the move to the list.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Net.Tests "UpdateSmoke"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.k: …`.
