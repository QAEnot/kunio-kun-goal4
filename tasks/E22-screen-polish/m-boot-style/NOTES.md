# E22.m: notes

## Godot-control screens before this task
| Screen | Where | Now |
|---|---|---|
| Boot (Play, Network, Options, developer items, ROM path row, message) | `Boot.tscn`, `RomPicker` | UI kit (`BootMenuScreen`/`BootView`), this task |
| ROM and capture file dialogs | `Boot.tscn` | stay native (card) |
| Join, Lobby panel | `JoinScreen`, `LobbyScreen` | UI kit (E22.l) |
| Options and its rebind overlay | `OptionsScreen`, `RebindDialog` | still Godot: E22.e rebuilds the settings screen in the UI kit, and the rebind prompt goes with it |
| Leave button over the lobby's game screens | `LobbyScreen` | still Godot until E22.f (leaving the room becomes an item of the settings screen) |

## Done
- Boot screen layout:
  - The title (wrapped), a dotted rule, then the items Играть / Сетевая игра... / Настройки....
  - In debug builds the developer's items follow in teal: Оригинальная игра (NES), ROM вместо пакета..., Старт со снимка....
  - Under the items: the pack's or ROM's message (white when loaded, red on an error). On an error the hint follows.
- Which items are enabled:
  - Items that need data stay grey and are skipped by the cursor until the pack or ROM is loaded.
  - Сетевая игра needs a pack.
- ROM вместо пакета opens the native file dialog directly. The path row (LineEdit, Обзор, Загрузить) is gone. The last ROM path from settings is the dialog's start path, and a debug build without a pack still loads it at start.
- Pack loading is unchanged (`FindPack`/`LoadPack`/`Load`), and so is the release flow (straight to the intro at start).
- Texts:
  - The developer items are shorter (RU/EN).
  - `boot.*` lines use `...` instead of `…`: they are now drawn by the pixel font.
  - Built-in glyph `\` (Windows paths in messages).
  - `FontTests` now exempts only `boot.dialog.*`.

## Checks
- `Game.Content.Tests` Font|Text: 22/22.
- Client smoke: new `KUNIO SMOKE BOOT ok`:
  - Play stays disabled and the cursor starts on Настройки before the data is loaded.
  - Once loaded, Up Up A chooses Играть.
  - 6 items in a developer build.
- Then KUNIO SMOKE OK. Screenshot `e22m-boot.png`.

## Open
- The developer's card asks for "no Godot-control screen" left. That holds after E22.e (settings with the rebind prompt) and E22.f (the lobby's Leave button).
