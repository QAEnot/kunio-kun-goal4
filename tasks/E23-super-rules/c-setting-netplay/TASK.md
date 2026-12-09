---
id: E23.c
title: The "Super shots: Original / Hack" game setting, the host's value in netplay
status: todo
estimate: 60m
depends: E23.b
scope: godot/Scripts/Settings/; godot/Scripts/Ui/; godot/locale/; src/Game.Net/; tests/Game.Net.Tests/; tasks/E23-super-rules/c-setting-netplay/
owner:
assignee: claude
needs: 
---

# E23.c The "Super shots: Original / Hack" game setting, the host's value in netplay

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The general settings have "Super shots: Original / Hack" (RU "Супер-удары: Оригинал / Хак"), default Hack, saved with the client's
settings. An offline match and a hosted match take it into `MatchConfig`; guests play the host's value and the lobby shows it; the
dedicated server has an option for it (default Hack).

## Read first
- `godot/Scripts/Settings/ClientSettings.cs`, `SettingsStore.cs`; the settings screen of E22.e if merged.
- How the view rule reaches `MatchConfig` and the lobby; `src/Game.Net/Server/ServerOptions.cs`.

## Steps
1. Setting, store key, RU/EN texts, settings item.
2. `MatchConfig.ShotRule` from the setting in the offline and host paths; lobby line; server option.
3. Godot smoke: a match starts with each value.

## Verify
`python scripts/task.py test Game.Net.Tests "Lobby|MatchConfig|ServerOptions"` and the client smoke.

## Done when
- [ ] Setting saved and used; netplay takes the host's value.
- [ ] `NOTES.md` written; `status: done`, committed with `E23.c: …`.
