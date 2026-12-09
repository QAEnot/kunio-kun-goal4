# E22.i: notes

## Done
- `UiColors.Choice(chosen, count, bright)`: the chosen value of a row is red (`UiColors.Used`, like used teams). A row with a single value stays white. The other values are white on a "bright" row (T358's main menu) and teal elsewhere.
- Where it applies:
  - UI kit rows: `UiOptionRow` (Команда1/2, SELECT, выбор хоста, погода, …) and `UiOptionGrid` (the mode block).
  - `UiToggle`: «+пенальти/+овертаймы» are red when on; the `+` stays white.
  - Screens with their own drawing:
    - match settings: the half time minutes;
    - tactics: the plan's chosen value (it was white among grey).
  - Not changed: white/teal items that are not a choice, such as the locker room menu (enabled items), the results winner, the kit screen cursor and the music list.
- Team select: while the Статы tab is shown, Up/Down/A do nothing for either side; B goes back to the Команды tab.
  - Left/Right still switch the tabs, as before.

## Checks
- Client smoke (`--smoke-pack`): KUNIO SMOKE OK; TEAM SELECT ok.
  - New check `stats`: on the stats tab, Down and A leave `Under(0)` and the pick unchanged; Left goes back to tab 0.
- Screenshots: e14b-main-menu, e14d-match-settings and e14e-weather show the chosen values in red.

## Scope
- Added `godot/Scripts/Boot/RomPicker.cs` for the smoke check only.
