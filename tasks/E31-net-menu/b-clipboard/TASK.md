---
id: E31.b
title: "Network menu: paste from the clipboard (Ctrl+V and the paste offer when typing starts)"
status: todo
estimate: 60m
depends: E31.a
scope: godot/Scripts/Ui/Screens/JoinMenuScreen.cs; godot/Scripts/Net/JoinScreen.cs; src/Game.Net/Client/NetConfigs.cs; src/Game.Net/Client/FieldPaste.cs; tests/Game.Net.Tests/Client/; data/text/; tasks/E31-net-menu/b-clipboard/
assignee: claude
owner:
needs:
---

# E31.b Network menu: paste from the clipboard

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
Every typed field of the network screen (Имя конфигурации, Адрес, Порт, Ключ, Имя игрока) takes the clipboard:
1. Ctrl+V while typing into the field or while the cursor just stands on it: the field's value is replaced by the pasted text.
2. When typing starts and the clipboard holds valid text, a confirm box in the game's style shows two lines «Enter — вставить
   из буфера» / «Esc — ввести вручную»; Enter (or A) pastes, Esc (or B) closes the box and leaves manual typing.

## Steps
1. Engine-free `FieldPaste.Clean(field, text)` → the value to paste or null: the first line only, trimmed, control characters
   refused; Адрес: letters, digits and `.:-[]` (an `address:port` puts the port into Порт too, IPv6 in brackets kept);
   Порт: digits 1–65535; Ключ / names: printable text within the field's limit (Имя игрока ≤ 32 UTF-8 bytes). Null for an
   empty or invalid clipboard (then no offer is shown, Ctrl+V shows a short message).
2. `JoinScreen._Input`: Ctrl+V (`Key.V` with Ctrl) in both states; `DisplayServer.ClipboardGet()`.
3. `JoinMenuScreen`: an offer state (`Offer`), drawn as the kit's framed box over the menu; keys while it is open go to it only.
4. Texts ru/en: net.paste_offer_1, net.paste_offer_2, net.paste_bad.
5. Tests `FieldPasteTests`: IPv4, host name, `host:port` split, IPv6, garbage, multi-line, port range, name byte limit.

## Done when
- [ ] Both variants work on every typed field; invalid clipboard never reaches a field.
- [ ] `NOTES.md` written; `status: done`.
