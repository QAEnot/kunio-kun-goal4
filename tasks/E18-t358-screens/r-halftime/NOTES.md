# E18.r notes: halftime scoreboard 00/08 and tie screen 00/0C

## Files
- `godot/Scripts/Loop/MatchRunner.cs`: a shots-mode change, only with `KUNIO_SCREENSHOTS` set.
  - It saves the score screens 00/08 and 00/0C as `flow-match-0008.png` and `flow-match-000C.png`, once per run, 60 shown frames after
    they open. They fade in at the start and out before the end; the last frame of the visit is black.
  - While one of them is shown, the autoplay's pads stay empty. Its random A/B closed 00/08 within about 25 steps.
  - The log line is `KUNIO FLOW shot scoreboard 00/08 at step N`.
- FlowPilot is unchanged.

## Confirmed
- The client's 00/08 (the original ROM) has the same "HALFTIME" as T358 (`match-04-0008-m0.png`): 319 of 319 text pixels are equal at
  the wide frame's offset (80, -3). No text change is needed.
- The other differences are not texts. The banner band is green in the client and blue in T358, and the score lamps differ. These are
  palette and surface differences of the hack, outside this leaf.
- In a flow run, 00/08 opens at about step 3250 and the break hold follows when it ends (00/08 → 02/04).

## Not done / open
- 00/0C (a tie after overtime, T358 shows "ITALY   JAPAN") was not reached: the smoke runs never end level. The shot is in place and
  fires in any shots run that ends in a tie.
- Whether the original's 00/0C team names equal the hack's Latin ones is therefore unverified. A search of the original ROM for the
  words under an unknown letter coding gave too many candidates.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors.
- `Test-GodotClient.ps1 -Pack scratchpad/pack18l -Shots scratchpad/shots18r`: FLOW ok (1-8); `flow-match-0008.png` saved at step 3765.
