---
id: E32.e
title: A simple document of all character skills (Russian, for players)
status: todo
estimate: 30m
depends: E7.y
scope: docs/SKILLS.ru.md; deploy/release/README.ru.txt; scripts/Build-Release.ps1; tasks/E32-t358-skills/e-skills-doc/
owner:
assignee:
needs:
---

# E32.e A simple document of all character skills (Russian, for players)

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`docs/SKILLS.ru.md`: every skill (editor name, E7.y), how to do it, who has it in the classic teams, notes; a section "Для всех" with the shot from the ball. No addresses or code.

## Context
E32 (GROUP.md): the developer wants the skills as in T358. Registry: `research/notes/T358-SKILLS.md`. Readers: players and mod authors; it goes into the release archive.

## Read first
- `research/notes/T358-SKILLS.md` ("Registry", "Who has what").
- `scripts/Build-Release.ps1` (how README.ru.txt is copied).

## Steps
1. Write the page.
2. Copy it into the archive next to the README; mention it in `deploy/release/README.ru.txt`.

## Do not
- Do not copy ROM-derived art.

## Verify
Build the archive (`scripts/Build-Release.ps1`) or check the script's copy list; the page opens in the archive.

## Done when
- [ ] Page reviewed by the developer.
- [ ] `NOTES.md` written; committed `E32.e: …`.
