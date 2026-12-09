# E20.i notes

## Files
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`: per side `KitStage` (Team → Field → Keeper → Done), `KitPick` per side,
  `TeamKits` rules (Initial / Cpu / Clashes), `KitChosen` event, `Clash`, the red `ClashLine` at y 58 (between the tabs and the
  lists), the figures drawn in the side's kit (before a pick: the kit the team under the cursor would start with), the side's marker
  "1"/"2" left of the figure being dressed.
- `godot/Scripts/Ui/Screens/TeamSelectView.cs`: `Kits(settings)` from T358's image (null without it: the old behaviour); saves a
  human side's kit (`MatchKitChoice.Remember`, only when reading pads); on Done fills `MatchKitChoice.Picks`.
- `godot/Scripts/Debug/FlowPilot.cs`: presses A while a side is choosing its kit.
- `godot/Scripts/Boot/RomPicker.cs`: team select smoke covers the kit stages, B back, tabs not switched, CPU kit, two humans' clash.
- `data/text/ru.json`, `en.json`: `teams.kit_clash`.

## Controls (developer, 2026-12-09)
- A on a team: the field player; Left/Right shirt, Up/Down shorts (16 each, wrapping); A or Start: the keeper, the same; A: done.
- B: Keeper → Field → back to the list; on a done side → its keeper. Player 1's B on the CPU side's list → their own keeper.
- A computer side takes a random non-clashing kit at once; if a human's later kit clashes with it, it takes another.
- Two humans with clashing shirts: the red line; the start is not blocked yet (E20.g).

## Confirmed
- Smoke: `KUNIO SMOKE TEAM SELECT ok: kits 110F / cpu CEE4`; `-Flow`: `KUNIO SMOKE FLOW ok …`, match kits from the screen's picks.
- Screenshot `artifacts/e20i/e20i-team-select-kit.png` (not committed): the left field player in the changed kit with marker "1".

## Hypotheses / open
- Without T358's image (original menus' packs) there are no kit stages (unchanged screen).
- The side's default is by team-select side (= config team); `MatchKitChoice.PicksFor` uses the match side (HostTeam). They differ only
  when HostTeam is 1 and nothing was chosen.

## Tests
- Godot smoke: TEAM SELECT ok, SMOKE OK; `-Flow`: FLOW ok (0-11, 2 locker rooms).

## Handoff
- E20.j: the locker room's Kit menu edits `MatchKitChoice.Picks[KitView.Team]` and calls `Remember`; reuse `teams.kit_clash`.
