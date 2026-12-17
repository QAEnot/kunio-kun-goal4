---
id: E31.a
title: "Network menu: several saved connection configs (Конфигурация №N, Left/Right, save/delete)"
status: done
estimate: 90m
depends:
scope: data/font/extra.json; tests/Game.Content.Tests/FontTests.cs; godot/Scripts/Ui/Screens/JoinMenuScreen.cs; godot/Scripts/Net/JoinScreen.cs; src/Game.Net/Client/NetConfigs.cs; tests/Game.Net.Tests/Client/; data/text/; tasks/E31-net-menu/a-configs/
assignee: claude
owner:
needs:
---

# E31.a Network menu: several saved connection configs

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The network screen keeps a list of named connection configs. Under the header «Сетевая игра» a line «Конфигурация №N» (or
«Новая конфигурация») with ◀ ▶; Left/Right cycle through the saved configs and then «Новая конфигурация» (empty fields), in a
loop both ways. Rows: Имя конфигурации, Адрес, Порт, Ключ, Имя игрока, Роль (E30.d, kept), then Сохранить конфигурацию,
Удалить конфигурацию, Создать игру, Подключиться к игре, Переподключиться (when shown), Назад, Дебаг-режим.

## Context
Developer 2026-12-17 (GROUP.md request 2). Today one config lives in `user://netplay.cfg` section `net`. The debug item opens
the E31.e screen; until E31.e it shows a message «в разработке».

## Steps
1. Engine-free `NetConfigs` (Game.Net/Client): a list of `NetConfig { Name, Address, Port, Key, PlayerName, Watch }`,
   `Current` index (Count = the new one), `Next()/Previous()` cyclic over Count + 1 positions, `Save(config)` (replaces the
   current or appends the new one and selects it), `Delete()` (removes the current; the new one cannot be deleted), the last
   used index. Serialised to and from a flat key/value form the Godot side writes with `ConfigFile` (sections `config.0..`,
   `state.current`); the old `net` section becomes config 1 (name = the address) on first load.
2. `JoinMenuScreen`: the config line with ◀ ▶ (Left/Right anywhere off the Роль row, not while typing), the new rows and
   items. Switching shows the stored values of the next config and drops unsaved edits (the message says so when there
   were edits).
3. `JoinScreen`: load/save `user://netplay.cfg` through `NetConfigs`; Создать/Подключиться still store the values into the
   current config (as today) and remember it as last used; Удалить asks «Удалить конфигурацию? A — да, B — нет».
4. Texts ru/en: net.config_no («Конфигурация №{0}»), net.config_new, net.config_name, net.player_name, net.save_config,
   net.delete_config, net.host_game, net.join_game, net.debug, net.config_saved, net.config_deleted, net.delete_confirm.
5. Tests `NetConfigsTests`: cycle both ways through the new one, save new/existing, delete, migration from the old section,
   round trip of the key/value form.

## Do not
- Do not change the Hello/lobby protocol. Do not store anything outside `user://`.

## Verify
`python scripts/task.py test Game.Net.Tests "NetConfigs"`, client build, Godot smoke (`KUNIO_SCREENSHOTS` picture of the join
screen `e22l-join.png` shows the new rows).

## Done when
- [ ] The screen as described; configs survive a restart; the old config is migrated.
- [ ] `NOTES.md` written; `status: done`.
