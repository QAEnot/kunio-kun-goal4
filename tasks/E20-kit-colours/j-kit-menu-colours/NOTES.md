# E20.j notes

## Files
- `godot/Scripts/Ui/Screens/KitScreen.cs`: rewritten. Items Футболка / Шорты / Футболка вратаря / Шорты вратаря with a swatch each,
  then Назад. Up/Down move with a wrap; Left/Right step the item's colour through T358's 16 with a wrap (◀ ▶ around the current
  swatch); event `Changed(KitPick)` at once; B, or A/Start on Назад, closes. The field player and keeper wear the kit below the list;
  a red `teams.kit_clash` line shows while the field kit clashes with the opponent's.
- `godot/Scripts/Ui/Screens/KitView.cs`: works on `MatchKitChoice.Picks` (fills them with `PicksFor` when they are not for this
  match's teams, e.g. no team select); each change sets `Picks[Team]`, logs `Kit: config team N (team T) wears FFKK[, clashes]` and
  saves it per team (`MatchKitChoice.Remember`; `KitView.Save` = false in the smoke). Swatches coloured from `KitPick.Colour`.
  The named-kit list (`Rows`, `KitRow`) is gone.
- `godot/Scripts/Ui/Screens/LockerRoomView.cs`: the Kit item is offered only with T358's image (the kit table); without it the
  named-kit path of `MatchKitChoice` stays as before, without a menu.
- `godot/Scripts/Debug/FlowPilot.cs`: the tour leaves the Kit menu with B.
- `godot/Scripts/Boot/RomPicker.cs`: KitSmoke drives the new menu.
- `data/text/ru.json`, `en.json`: `kit.shirt`, `kit.shorts`, `kit.keeper_shirt`, `kit.keeper_shorts` (`kit.default` dropped;
  Назад is `common.back`).

## Confirmed
- Smoke: `KUNIO SMOKE KIT ok: menu 0000 -> FA10` (Right on the shirt, Up wraps to Назад, Left on the shorts, Right on the keeper's
  shorts, then the shirt stepped until it clashes with the CPU's random kit: the clash shows; A on an item does not close, B does).
- Screenshot `artifacts/e20j/e20j-kit.png`: the menu with the clash line and the figures.

## Hypotheses / open
- The saving is not exercised by the smoke (it would write the developer's settings file); `Remember` is the same call team
  select uses (E20.i).
- Netplay kit choice still uses the named kits (lobby); not touched.

## Tests
- `./scripts/Test-GodotClient.ps1`: SMOKE OK (KIT, TEAM SELECT and the rest).
- `./scripts/Test-GodotClient.ps1 -Flow`: `KUNIO SMOKE FLOW ok: 1-8, winner 2, locker rooms 2`.

## Handoff
- E20.g: block the start on a clash between two human kits (team select and the Kit menu both expose `Clash`).
