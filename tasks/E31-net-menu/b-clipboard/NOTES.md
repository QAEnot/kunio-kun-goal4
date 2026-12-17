# E31.b Notes: paste from the clipboard

## Files
- New `src/Game.Net/Client/FieldPaste.cs`: `FieldPaste.Clean(field, clipboard)` → `PastedText { Value, Port }` or null. First line
  only, trimmed; control characters and surrogates (emoji: no glyph) refuse. Адрес: ASCII letters/digits and `. - : [ ]`;
  `host:port` (exactly one colon) and `[v6]:port` split the port off; bare IPv6 kept; a leading `.`/`-` refused; ≤ 64 chars.
  Порт: digits 1–65535. Имя конфига / Ключ: ≤ 32 chars; Имя игрока: ≤ 32 chars and ≤ 32 UTF-8 bytes.
- `godot/Scripts/Ui/Screens/JoinMenuScreen.cs`: `FieldAtCursor`, `Paste(field, text)` (replaces the value; an address's port goes
  into Порт); a message (e.g. a refused paste, or E30.i's net.join_key) now shows while typing instead of the typing hint, and
  typing clears it.
- `godot/Scripts/Net/JoinScreen.cs`:
  - Variant 1: Ctrl+V (also Cmd+V, Shift+Insert; Keycode or PhysicalKeycode V, so a Cyrillic layout works) on the field being
    typed into or the field under the cursor → paste, or net.paste_bad.
  - Variant 2: when typing starts (`EditChanged(true)`) and the clipboard has a valid text for that field that differs from its
    value → `Ask(net.paste_offer_1, net.paste_offer_2)` (E31.a's box). While it is open: Enter (or Ctrl+V) pastes, Esc closes it;
    key repeats ignored; typing stays on after either answer.
  - Smoke pictures: after `e22l-join.png` the netplay smoke opens the offer box and saves `e31b-paste-offer.png`.
- `data/text/ru.json`, `en.json`: net.paste_offer_1, net.paste_offer_2, net.paste_bad.

## Tests
- `Game.Net.Tests` filter FieldPaste: 30/30 passed.
- Client build ok; Godot `--smoke-netplay` with KUNIO_SCREENSHOTS: exit 0, hashes-equal; `e31b-paste-offer.png` shows the framed
  two-line box over the menu.
- Not checked by a test: the real system clipboard in a window (headless has none); worth a manual try by the developer.
