# E31.a Notes: several saved connection configs

## Files
- New `src/Game.Net/Client/NetConfigs.cs`: `NetConfig` (Name, Address, Port, Key, PlayerName, Watch; all strings as typed) and
  `NetConfigs` (Current 0..Count, Count = «Новая конфигурация»; Next/Previous cyclic over Count + 1; Save replaces or appends;
  Delete removes the current one, the position stays: the next config, or the new one after the last; ToSections/FromSections).
- `godot/Scripts/Ui/Screens/JoinMenuScreen.cs`: the line «◀ Конфигурация №N ▶» / «◀ Новая конфигурация ▶» under the header;
  rows Имя конфига, Адрес, Порт UDP, Ключ, Имя игрока, Роль, then Сохранить конфигурацию, Удалить конфигурацию (dim for the new
  one), Создать игру, Подключиться к игре, Переподключиться (when shown), Назад, Дебаг-режим. Left/Right off the Роль row switch
  configs (unsaved edits dropped, message net.config_dropped). A generic two-line question box `Ask`/`Answer`/`Prompt`
  (A/Start yes, B no; drawn with the locker room's 2 px frame), used by Удалить and ready for E31.b's paste offer. Rows 11 px
  apart (13 rows fit above the message at y 194). Constructor now takes `NetConfigs`.
- `godot/Scripts/Net/JoinScreen.cs`: `user://netplay.cfg` read into sections of strings (`Variant.ToString`) → `NetConfigs`;
  written back on Сохранить, Удалить, a switch (the shown index is remembered in `state.current`) and Создать/Подключиться.
  Создать/Подключиться update a stored config with the values used (as before); on the new config they do not create one
  (only Сохранить does). Empty config name on save → the address. Дебаг-режим shows net.debug_soon until E31.e.
- `data/text/ru.json`, `en.json`: net.config_no, config_new, config_name, player_name, save_config, delete_config, host_game,
  join_game, debug, debug_soon, config_saved, config_deleted, delete_confirm, confirm_keys, delete_new, config_dropped.
- `data/font/extra.json`: our own glyphs for `№`, `«`, `»` (missing from the T358 font: «Конфигурация №1» drew a box; the 38
  ru texts with «» drew boxes too). `tests/Game.Content.Tests/FontTests.cs`: the built-in glyph list updated.

## Behaviour confirmed
- Migration: the old section `net` (address, port, key, name, watch) becomes config 1 named by its address; seen in the smoke
  picture (the developer's 147.45.108.34 config shown as Конфигурация №1). The old section is dropped at the next write.
- Storage: sections `config.0..N-1` (name, address, port, key, player, watch) and `state` (current).

## Tests
- `Game.Net.Tests` filter NetConfigs: 7/7 passed.
- `Game.Content.Tests` filter Font: 12/13; `T358FontWithTheBuiltInGlyphsCoversTheScreens` fails **also on phase-0-foundation
  before this task** (uncovered `" $ < > [ …` in other texts); not caused here, left for a separate fix.
- Client build ok; Godot `--smoke-netplay` with KUNIO_SCREENSHOTS: exit 0, hashes-equal, `e22l-join.png` shows the new layout.

## Handoff
- E31.b: use `JoinMenuScreen.Ask` for the paste offer; `JoinScreen._Input` must route Enter/Esc to `Answer` while `Prompt` is open
  during typing (today the pads answer it only when not typing).
- E31.e: `JoinScreen.Choose` case `Row.Debug` opens the debug screen; the player name is `_menu.Value(Row.Name)`.
