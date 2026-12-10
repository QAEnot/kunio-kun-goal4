# E7.q notes

## Done
- `src/Game.Core/Shots/ShotPreview.cs`: `ShotPreview.Run(rom, rule, superId, kick..., frameLimit)` → `ShotPath` (frames X/Y/Z,
  super, subtype; chain of ids; end Goal/Landed/Missed/Left/Limit); `IsSuper(rule, id)` (original 0-$2B, T358 0-$30 without $2D).
  Runs `ClassicShot.RunHandler` + `ClassicBallBounds.Run` on a blank RAM under a `ClassicStepState` with the rule; chooser skipped.
- Names: `editor.super.xx` (lowercase hex; text ids must be lowercase) for every super of a team file, RU/EN;
  `TeamSheet.SuperKey(id)`. Shape and team in the name; table in research/notes/SHOT_DATA.md §5.
- Editor: super column shows "$id name"; selecting a player runs the player's super and draws top and side views (`ShotPreviewView`,
  colours by subtype, goal line, kick point); line "chain $id/subtype → ...; N frames; end"; checkbox "T358 super rules"
  (default from settings.ShotRule). Ids that are not supers under the original rule show a message instead.
- Smoke TEAM EDITOR also checks Brazil's preview ($1D, chain > 1 link, Goal).

## Tests
- Game.Core.Tests `ShotPreviewTests` 4/4: every super of both rules ends (Goal/Landed/Missed, 10-200 frames); every classic team
  super differs from the ordinary shot and scores from mid-field; chains 09 (original 09,11,12,13; T358 09,11,2F,30), 08, 0D;
  subtype 5 holds, subtype 1 skims the ground, subtype 3 goes over the bar.
- Game.Content.Tests `EverySuperHasAName` (+ TeamRegistry, Font, PlayerNames, TextTable 28/28).

## Limits / open
- The ten "straight" supers fly alike; they differ only in ball frames (not drawn). Next: draw the ball frames from the pack.
- Fixed kick point (mid-field, facing right); no keeper or players; power fixed at $28.
- The 1024 px window cuts the side view and the super column; the editor layout needs a wider window or a scroll (E7.l).
