# E22.p notes

## Files
- `godot/Scripts/Loop/MatchRunner.cs`, `godot/Scripts/Net/NetMatchRunner.cs`: on stadium screens (`TakenStadium`) the backdrop
  (the bars beside the picture) is black instead of `Backdrop.EdgeColour` taken every frame.
- `src/Game.Presentation/ClassicPresentation.cs`: with the stadium art on 00/0A the sprite layer is off and no T358 figures are
  emitted; 00/05 and 00/08 unchanged.
- `research/notes/T358-MATCH.md`: one line on the decision.

## Confirmed
- Cause of the flicker: `EdgeColour` takes the most frequent colour of the picture's two outer columns every frame; while the
  crowd pans (00/0A) the outer columns cross crowd tiles of several colours, so the bars' colour changed from frame to frame.

## Decisions (developer 2026-12-10)
- Bars on the stadium screens in one colour (black chosen: the developer called them black bars).
- 00/0A: no figures, and no winners shown, until the hack's 00/0A logic is traced. Without the T358 stadium art the original's
  sprites stay.
- `T358Players.StadiumFrame`/`EmitStadium` keep their 00/0A mapping (unused now) for when figures return.

## Tests
- `task.py test Game.Presentation.Tests "T358Stadium|T358Players|ModernView"`: 9/9.
- Client flow smoke with screenshots after the merge (see the report).

## Handoff
- Closed (developer 2026-12-10, not important for now): what the hack draws on 00/0A and when (CPU-vs-CPU shows two figures, the player's win showed none).
