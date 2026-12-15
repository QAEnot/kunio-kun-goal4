# E25.d notes

## Files
- `godot/Scripts/Ui/Screens/TeamSelectView.cs`: `Kept(side)`: with `Series.Games > 0` the side's last match pick
  (`MatchKitChoice.Picks[side]`, set by team select, the Kit menu and `PicksFor`) is the side's initial kit for every
  team and the computer side's kit unless it clashes.

## Hypotheses
- Config team = side on the offline team select (as E20.i's comment says); a swap of sides would move the kits too.

## Tests
- Client build ok; client smoke by `task.py finish` (the smoke's series has no games, so the old path is covered).
