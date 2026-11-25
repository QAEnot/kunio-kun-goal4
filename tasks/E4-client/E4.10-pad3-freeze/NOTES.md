# E4.10 notes

## Files
- `src/Game.Core/ClassicPadPoll.cs`:
  - `ClassicStepState` (new): `Pad3Freeze`, what a step leaves besides RAM;
  - `FreezeFrame(ram, host)`: one pass of the 07:CEA0 loop. That is the NMI wait (`ClassicNmi.Frame`: sink, weather,
    sound driver), the poll 07:EDCD and the new pad 3 Select test; on a resume `$51 := 0`;
  - `DebugFreeze` is now `while (!FreezeFrame)`, kept for hosts that give new pads on every poll.
- `src/Game.Core/ClassicMatchStep.cs`: `Run(…, ClassicStepState? state)`.
  - With a state, a step that enters the freeze runs C478, C2A8, the CEA0 test and the first frozen frame, then ends.
  - Each following step is one frozen frame.
  - The step that sees the new Select press goes on at C482 (the rest of the step and its frames), in the same call.
  - Without a state, the old in-call loop.
- `src/Game.Core/ClassicMatch.cs`:
  - `SnapshotSize = 0x801`; `SaveState` = RAM + 1 flag byte;
  - `LoadState` takes a snapshot or a bare RAM image;
  - `Frozen`;
  - `Hash()` covers the flag only while frozen, so all existing hashes are unchanged.
- `src/Game.Presentation/ClassicPresentation.cs`: `StepState`, passed to every step.
- `src/Game.Server/ServerPlay.cs`: the replay start is the RAM (`ClassicReplay` takes 0x800 bytes; a new match is
  never frozen).
- Tests:
  - `tests/Game.Core.Tests/Start/Pad3FreezeTests.cs` (new);
  - `MainLoopOracle`: `Waits` internal, `OracleHost.Pad3`;
  - `tests/Game.Presentation.Tests/FourPadRandomTests.cs` (new).

## Confirmed
- **ROM 07:CEA0..CEBC** (via C47F):
  - while pad 3 has a new Select press (`$0A` bit 5), the CPU waits for an NMI (`$51` change), polls the pads and
    tests again;
  - a new press ends it with `$51 := 0`;
  - on the console the state "inside the loop" is the CPU position, not RAM, so Core carries it as `Pad3Freeze`.
- **Freeze → resume after 2, 4 and 9 frozen frames** (match state after the default route + 120 steps):
  - the ROM runs it in one call with per-poll pads (pad 3 on `$4016` bit 1, NMI at CEA9);
  - Core runs 2/4/9 steps;
  - RAM equal outside the interrupt domain;
  - NMIs equal: 5/7/12 = frozen frames + 3 step frames.
- **Random 4-pad bytes from power-on** (seed 12345, no Start): 2000 steps without a hang, 57 freezes over 875 frozen
  steps. Before E4.10 step 14 hung forever.

## Hypotheses
- A frozen step has one frame. With the client's pacing (a step when the queue is empty) the freeze shows one frame
  per console frame, as on the console. Not checked by hand with a third pad.

## Tests
- `Pad3FreezeTests`: 4 passed (3 ROM comparisons, snapshot/hash).
- `FourPadRandomTests`: passed.
- Full Release solution:
  | Project | Passed | Skipped |
  |---|---|---|
  | Core | 502 | 5 |
  | Presentation | 136 | 5 |
  | Oracle | 82 | 1 |
  | Content | 39 | 0 |
  | Audio | 51 | 0 |
- Client smoke (default, Play + autoplay, capture + input): passed.

## Handoff
- E5.g (rollback): a snapshot is `ClassicMatch.SaveState()` (0x801 bytes), not the RAM alone.
- E4.12: the random test avoids Start, because Start during the attract demo stops Core (E4.12). E4.12 should
  remove that restriction.
