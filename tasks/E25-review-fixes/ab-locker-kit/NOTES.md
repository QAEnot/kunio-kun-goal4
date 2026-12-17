# E25.ab notes

## Files
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs`: `LockerFigures` carries the side's `KitPick`; the coach wears its field kit, the
  captain (a keeper body) its keeper kit.
- `godot/Scripts/Ui/Screens/LockerRoomView.cs`: the pick from `MatchKitChoice.Picks` (filled by `PicksFor` when missing, as
  `KitView`); the side's default without T358's image.
- `godot/Scripts/Net/NetLockerView.cs`: the lobby's pick (`LobbyState.Pick(side)`).
- `godot/Scripts/Ui/Screens/KitView.cs`: the Kit menu keeps its pick under `config.Team(Team)` (was the art team id, which
  `PicksFor`/`Clash` reject for a mod team, so the change was lost).

## Confirmed
- Cause: the figures were drawn in `T358SpriteImage.MenuKits[side]` (the hack's boot kits $00/$3A) whatever was picked; offline the
  "side" was also the config team, not the host-relative side.

## Tests
- Client build ok; client smoke by `task.py finish`.
