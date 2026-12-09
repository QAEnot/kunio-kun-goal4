# E20.h notes

## Files
- `src/Game.Presentation/Modern/KitPick.cs` (new): field and keeper kit bytes of T358's table; `ToKit` (RGB roles: shirt, shirt
  shade, shorts, shorts shade), `Colour`, `Clashes` (KitClash's shirt test), `Default(side)`, `RandomAgainst`, `ToMatchKits`, saved
  form "FFKK".
- `godot/Scripts/Settings/ClientSettings.cs`, `SettingsStore.cs`: `Kits` (14 strings by team id), section `[kits] teams = "- 0A3A …"`.
- `godot/Scripts/Boot/MatchKitChoice.cs`: `Picks` (by config team, with the team id), `ClearPicks`, `Saved`, `Remember`, `PicksFor`;
  `Build` takes the picks when the pack has T358's image (else the named kits path of E20.d as before).
- `godot/Scripts/Boot/RomPicker.cs`: the kit smoke checks the pick path (human pick worn, CPU pick does not clash).
- `tests/Game.Presentation.Tests/Modern/KitPickTests.cs` (new).

## Confirmed
- T358's kit table: 16 different colours, the same set for shirts and shorts in different orders (dump: shirt 0 #FCFCFC, 1 #006FEB,
  2 #4B0082, 3 #DC143C, 4 #189A39, 5 #8552BE, 6 #FF0000, 7 #FF00FF, 8 #202020, 9 #902411, A #34C0DD, B #00FF00, C #FFFF00, D #FF6800,
  E #004040, F #900030).
- Boot code (PRG $1FCF07-$1FCF42) clears `$07AC-$07AF`, then `$07AD` = `$07AF` = `$3A`: keepers wear the side's field kit. A swap
  routine at PRG $1FD2DC exchanges sides (half time).
- The original gives no per-team kit colour: `KitClash.PaletteColour(team, 2)` is white for all 14 teams; T358's colour blocks
  team + 1 are flag/emblem colours. So the default pick is by side (`$00` left, `$3A` right), not by team.

## Hypotheses / open
- Two humans with clashing picks: the guest is darkened for now (`KitClash.Resolve` with no guest list) until E20.g blocks the start.
- The AI pick is random per process start (TickCount seed) and kept in `Picks` for the match's teams.

## Tests
- `Game.Presentation.Tests` "KitPick|KitClash|KitTests": 7/7 passed (the T358 parts with the private ROM).
- Godot smoke: `KUNIO SMOKE KIT ok`, `KUNIO SMOKE OK`; `-Play -SameTeam -Autoplay`: `Match kits: side 0 … #4B0082, side 1 … #FFFF00`.

## Handoff
- E20.i: team select sets `MatchKitChoice.Picks[configTeam] = (team, pick)` (call `ClearPicks` on entry), shows `UiObject.Kit =
  pick.Field / pick.Keeper`, `Remember(team, pick)` for human sides, `KitPick.RandomAgainst` for a CPU side, `KitPick.Clashes` for the
  warning.
- E20.j: the Kit menu edits `Picks[KitView.Team]` and calls `Remember`.
