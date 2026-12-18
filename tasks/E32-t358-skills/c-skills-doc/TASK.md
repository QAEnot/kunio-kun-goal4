---
id: E32.c
title: A simple document of all character skills (Russian, for players)
status: todo
estimate: 30m
depends: E7.y
scope: docs/SKILLS.ru.md; deploy/release/README.ru.txt; scripts/Build-Release.ps1; tasks/E32-t358-skills/c-skills-doc/
owner:
assignee:
needs:
---

# E32.c Skills document

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`docs/SKILLS.ru.md`: a short Russian page for players and mod authors: every skill (name as in the editor, E7.y), how to do it
(buttons, situation), who has it in the classic teams, notes (Spinner only for keepers). A section "Для всех" with the shot from
the ball. No addresses or code.

## Steps
1. Write the page from `research/notes/T358-SKILLS.md` (tables "Registry", "Who has what") with the editor's names.
2. Put it into the release archive next to the README (`scripts/Build-Release.ps1`) and mention it in `deploy/release/README.ru.txt`.

## Done when
- [ ] Page reviewed by the developer; archive contains it.
- [ ] `NOTES.md`; committed `E32.c: …`.
