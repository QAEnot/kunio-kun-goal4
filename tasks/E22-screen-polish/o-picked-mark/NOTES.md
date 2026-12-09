# E22.o: notes

## Done
- Colours as before E22.i: the chosen value of a row is white, the others teal (white on T358's bright rows).
  `UiColors.Choice(chosen, picked, bright)` no longer returns red.
- A value the player changed on the screen is marked:
  - colour `UiColors.Picked` = NES $38 (pale cream, a slightly different tone of the white);
  - a dotted underline one line under the glyphs (`UiCanvas.PickedMark`, `UiCanvas.Choice`).
- `Picked` is set by `Step` on `UiOptionRow`, `UiOptionGrid`, `UiToggle` (marked while on), `UiValueRow`; `UiActionRow.Picked`
  for a rebound key.
- Own drawing: match settings half time (the own value keeps T358's white dots instead of the mark), tactics plan values
  (`TacticsScreen.State.PlanPicked`, bit per row), settings keys and values (`SettingsMenuScreen._picked`, kept over rebuilds;
  "По умолчанию" clears the keys' marks).
- Red stays for used teams, warnings, draft picks.
- Fix (developer's report 2026-12-09): the boot screen run from the editor showed boxes. `BootView` is made before the pack
  loads, with the built-in font (no Cyrillic). `UiScreenView.ReloadContent` takes the pack's font, palette and menu objects
  again; `RomPicker.SetLoaded(true)` calls it. The smoke never saw it: its boot view is made after the pack.

## Hypotheses / open
- With no pack at all the Russian boot texts are still boxes (built-in font is Latin only).

## Checks
- Client build clean; client smoke (`Test-GodotClient.ps1 -Shots`): KUNIO SMOKE FLOW ok, BOOT ok with the new check `font`
  (the main boot view covers "Ж" after the pack loads).
- Screenshots: e14b-main-menu (CPU, 3, PK:Тренировка, Да picked), e14d-match-settings, e22e-settings-controls (pad 4, key K).
