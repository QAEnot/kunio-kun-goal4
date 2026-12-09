# E22.f: notes

## Done
- `Boot/SettingsOverlay.cs`: a node on the root (installed by the boot scene next to `ResetKey`, ProcessMode Always).
  - Esc (an unhandled key press) opens `OptionsScreen` in a CanvasLayer (layer 100) over the current scene.
  - Leaving the settings (Назад, B on the first row, Esc) saves them and closes the overlay; the game goes on where it was.
  - Not opened over the boot's own settings scene, nor while Ctrl+R's question is open; Ctrl+R closes it.
- Offline: the tree is paused while open (menus and the match stop).
- Network game: no pause. `PadReader.Block` makes every other reader read released pads, so the own pad sends a neutral
  input. The main page gets «Покинуть комнату» (`SettingsMenuScreen.InRoom`, `LeaveRoom`): leave the room, open the join screen.
  - `NetMatchRunner`'s old Esc (leave the room at once, E5.m) is removed.
- On close: every reader ignores what is held (the press that closed the settings) and takes the saved bindings, so a key
  rebound in the overlay works at once in the match (`PadReader.FollowSaved`; off for the smoke's default bindings).
- `OptionsScreen`: `Overlay` mode (no scene change, `Closed`), `InRoom`, `LeaveRoom`; `UiScreenView.Overlay` exempts its reader.
- Texts: `settings.leave_room` (ru/en).

## Open
- A language changed in the overlay relabels the screens under it only when they are rebuilt (next screen).
- `docs/NETPLAY.md` does not mention Esc; nothing to fix there.

## Checks
- Flow smoke `--smoke-flow --smoke-esc` (fixed fps 15): `KUNIO SMOKE FLOW ok … esc=menu,match`.
  - Esc on the main menu and 2 s into the first match: open, tree paused, `MatchRunner.Ticks` unchanged over 20 frames,
    Esc again closes and unpauses. Screenshots e22f-esc-menu.png, e22f-esc-match.png.
- Netplay smoke: `hashes-equal … esc=runs`. The overlay is open for 60 shown frames of the match, the tree is not paused,
  «Покинуть комнату» is there; then closed; hashes still equal (7 checked). Screenshot e22f-esc-net.png.
