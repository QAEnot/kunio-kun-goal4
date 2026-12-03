---
id: E17.b
title: How T358 passes (every pass but the kickoff's)
status: done
estimate: 60m
depends: E17.a
scope: research/notes/T358-PASSES.md; research/T358Sprites/; E17-controls/b-t358-passes/
owner:
assignee: claude
needs: rom
---

# E17.b How T358 passes (every pass but the kickoff's)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A research note on every pass of the T358 hack: trigger, target, height and speed, the effect of holding the button, curl.

## Context
Developer, 2026-12-03, after E17.a: "работает только короткий пас по земле. пасы в воздухе не подчиняются логике. подкрутка работает
уже после потери контроля над мячом. Разбери как работают все возможные пасы в Т358. Исключение - пас с разводки."

## Steps
1. Runs of `T358Machine` with pad 0's player on the ball: press lengths, directions, curl.
2. Read the changed code: pass setup, profile, the held-pass shot.

## Verify
`dotnet run --project research/T358Sprites -- <t358.nes> artifacts/t358/e17b passes holds|matrix|curl|trick|threshold`.

## Done when
- [x] `research/notes/T358-PASSES.md`; `NOTES.md`; `status: done`.
