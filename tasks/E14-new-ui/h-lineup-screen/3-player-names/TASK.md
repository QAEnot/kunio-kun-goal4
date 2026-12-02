---
id: E14.h.3
title: Player names in Russian and English
status: done
estimate: 30m
depends: 
scope: data/text/; src/Game.Content/; tests/Game.Content.Tests/; tools/Kunio.PackBuilder/; docs/CONTENT_PACKS.md; E14-new-ui/h-lineup-screen/3-player-names/
owner:
assignee: claude
needs: rom
---

# E14.h.3 Player names in Russian and English

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The tactics cards show the players' names (T358: "Кунио", "Ерицунэ", "Саджи", "Хорибата", "Ивакабэ", "Гэнэй" for Japan 1). 84 names.
Developer, 2026-12-02: the names are read from their T358 ROM by the pack builder into the local pack (not committed, like the font,
`T358Font`): find where T358 keeps them (its tactics screen 02/87 draws them; tile dump + font map), add a pack file kind or a text table
in the pack, English names stay ours (transliteration) or the original's.
