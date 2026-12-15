# E27.c notes

## Files
- `src/Game.Core/Shots/ShotPreview.cs`: `ShotFrame` also carries the ball's animation byte `$80`, sprite set `$6D` and the CHR bank `$05BB`
  (far $16 run on the preview RAM each frame); the ball's sprite set comes from 00:BDC9 as at kickoff.
- `src/Game.Presentation/Modern/BallSprite.cs` (new): the ball as the match draws it (04:8031 metasprite, pattern table $1000 with
  R2 = $05B8 = 8 and R5 = the ball's bank, colours from 07:D0D5 with the dry ball's palette 07:D617[2] at brightness $40).
- `godot/Scripts/TeamEditor/SupersView.cs` (new): tab "Супер-удары": list of the 48 ids of the T358 rule ($00-$30 without $2D) with
  names, owners in the tooltip and the info line; "+ Новый" over the list (disabled until E27.h); rule checkbox; kicker = a character of
  the shown team; play / pause / step / restart; phase table (link, subtype, frames, ball frames).
- `godot/Scripts/TeamEditor/ShotPreviewView.cs`: animated mode: the kicker plays movement $09's T358 script up to its kick frame, then
  the ball flies with its frames and shadow (above: lifted by its height, as the game shows it; side: height), the path faded.
- `godot/Scripts/TeamEditor/TeamEditorView.cs`: third tab; the Team tab lost the trajectory; selecting a character's row (or changing
  its super) shows that super with that character kicking; `--supers` opens the tab; `Supers`.
- `godot/Scripts/Boot/RomPicker.cs`: TEAM EDITOR smoke checks the tab's super and ball looks.
- `data/text/*.json`: `editor.tab.supers`, `editor.supers.*`; `editor.preview` (old title) removed.

## Confirmed
- 400 steps into a match: PPUCTRL shadow `$4C` bit 3 set (sprites at $1000), bank select shadow `$4E` bit 7 clear (R2-R5 there),
  `$05B8` = 8, the ball's sprite set = the preview's, the ball's palette row 0 = the preview's colours 1-3 (`BallSpriteTests`).

## Hypotheses to verify
- Frame $45 is tile $D2, blank in CHR bank $0E: the ball is not drawn in super $05's link $2A and in most of $19 (Cameroon); only the
  shadow shows. Check in Mesen (a Cameroon super) before taking it as the original's look.
- The kick pose is movement $09's script (06:8296); the launch tick is the first tick of its last distinct frame (not the `$F0` ball
  request of the script).

## Tests
- `Game.Presentation.Tests` `BallSprite` 3/3; `Game.Core.Tests` `ShotPreview` 4/4.
- Editor window (Brazil, supers tab): list, kicker, ball at the goal, chain $1D/$27, phases.
