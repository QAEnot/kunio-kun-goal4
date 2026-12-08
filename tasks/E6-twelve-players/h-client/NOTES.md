# E6.h notes

## Files
- `godot/Scripts/Input/LocalHumans.cs` (new): the local pads play the humans in number order (`Map`; fixed in E6.i: the first
  version gave pad k human k + 1, which refused a 1 v 3, humans 1, 2, 4, 6); `Spread`: 4 bytes → 12 by human number (the others
  get 0); `Check`: at most 4 humans for local play.
- `godot/Scripts/Loop/MatchRunner.cs`: an extended match (`KunioSession.StartHumans`) gets its `HumanControl` and steps 12 bytes
  (`StepPads`), the smoke fast-forward too.
- Outside `scope:` (needed for the client path):
  - `src/Game.Presentation/ClassicPresentation.cs`: `Step` takes 12 bytes with `StepState.Humans` (poll and slot pads through
    `HumanWindow`, as `ClassicMatch.Step`); the client steps through it, not through `ClassicMatch`.
  - `godot/Scripts/Video/PpuFrameSource.cs`: `Humans` property; the pad buffer takes 4 or 12 bytes.
  - `godot/Scripts/Boot/KunioSession.cs`: `StartHumans`; `godot/Scripts/Ui/Screens/WeatherView.cs`: the E6.d refusal replaced by
    `LocalHumans.Check`, `Use` keeps the humans.
  - `src/Game.Presentation/Modern/Hud.cs`: the mini-map and the pause label use `HumanMarkers`.
- `src/Game.Presentation/Modern/HumanMarkers.cs` (new): human number per object (from `HumanControl` for every human, else the four
  pads' slots) and the human of a RAM pad slot (the pause owner: the slot's resident).
- `tests/Game.Presentation.Tests/HumanMarkerTests.cs` (new, 3 tests).

## Confirmed
- 2 v 2 with the humans on positions 2/4 (objects 4, 8 / 5, 9): the presentation's 12-byte steps give the same game state as
  `ClassicMatch.Step` at each of 1500 random steps (screen bytes, object positions, ball owner, score, clock, `$0650`, `$0568`);
  the match is in play at the end (1:1, slots `04 05 08 09`), the mini-map numbers 1, 2, 3, 4 on objects 4, 5, 8, 9.
- The whole RAM is not comparable: the presentation writes sprite and NMI bytes (`$22..`, `$0200..`) that the headless match does
  not, also in the classic 4-pad path.
- Extended markers include humans outside the RAM slots (human 12 on object 9 with slots 4/5/8/9: numbers from `HumanControl`).

## Hypotheses / open
- The ROM's own on-field markers (objects $0E-$12, 06:BECC) still follow the four RAM slots and show the slot's marker, not the human
  number; a number over every human on the field (not only on the mini-map) needs a drawn overlay — not done; for the developer.
- Pause: only the residents' Start pauses (E6.g notes); in a 2 v 2 every human is a resident, so local play is not affected.
- Manual check by the developer: a 2 v 2 with the humans on positions 2/4 in the client.

## Tests
- `Game.Presentation.Tests`: `HumanMarkerTests|HudTests|ModernViewTests|ClassicPresentationTests|MatchOverTests`: 22 passed, 0 failed.
- Client build (`godot/Kunio.Client.csproj`): 0 errors.

## Handoff
- E6.i soak; E5 sends the network humans' bytes (5-12) into the same 12-byte step.
