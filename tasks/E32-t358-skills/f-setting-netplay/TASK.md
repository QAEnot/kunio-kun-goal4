---
id: E32.f
title: The "Skills: Original / Hack" game setting, the host's value in netplay
status: done
estimate: 60m
depends: E32.d
scope: docs/SKILLS.ru.md; godot/Scripts/Settings/; godot/Scripts/Ui/; godot/locale/; data/text/; src/Game.Net/; src/Game.Server/; tests/Game.Net.Tests/; tasks/E32-t358-skills/f-setting-netplay/
owner:
assignee:
needs:
---

# E32.f The "Skills: Original / Hack" setting

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
The general settings have "Skills: Original / Hack" (RU "Навыки: Оригинал / Хак"), default Hack, saved with the client's settings.
An offline and a hosted match pass it into `MatchConfig` and on to Core's `T358Skills` switch (E32.c/d); guests play the host's value
and the lobby shows it; the dedicated server has an option for it (default Hack).

## Context
Developer, 2026-12-18 (E32 GROUP.md). The same path exists for the supers: E23.c (`tasks/E23-super-rules/c-setting-netplay/NOTES.md`).

## Read first
- `tasks/E23-super-rules/c-setting-netplay/NOTES.md`: every file the supers setting touched; mirror it.
- E32.c/d `NOTES.md`: the Core switch.

## Steps
1. Setting, strings RU/EN, save/load.
2. `MatchConfig` field (wire format version as E23.c did), lobby line, server option `server.default.conf`.
3. Tests: config round trip, guest takes the host's value.
4. Texts for the two modes (E32.a/b findings): `docs/SKILLS.ru.md` and the editor tips `editor.skill.20`/`.01` in
   `data/text/*.json`: in Hack the Jump volley ignores the checkbox (Sadzhi always, everyone in wind, humans only) and
   nobody gets Lightning protection; in Original both follow the checkbox/condition.

## Do not
- Do not change the supers setting or the classic flow.

## Verify
`python scripts/task.py test Game.Net.Tests "<MatchConfig filter>"`; client smoke by `task.py finish`.

## Done when
- [x] Setting works offline and hosted; server option documented.
- [x] `NOTES.md` written; committed `E32.f: …`.
