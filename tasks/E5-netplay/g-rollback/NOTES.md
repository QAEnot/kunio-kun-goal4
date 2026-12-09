# E5.g Client rollback core: notes

## Files
- `src/Game.Net/Client/Rollback/RollbackSession.cs`: NETPLAY §7.2 for one client:
  - own input with delay d; prediction of the others;
  - a snapshot before every unconfirmed step; rollback and re-simulation; a hold when the window is full;
  - confirmed hashes (`StepConfirmed`) and server-hash comparison (`Desync`); `OwnInput()` for the Input message;
  - counters `Rollbacks`, `ResimulatedSteps`, `TooFarAhead`.
- `src/Game.Net/Simulation/INetMatch.cs` and `ClassicNetMatch.cs`: `LoadState` added. The fake in the server tests throws on it.
- `tests/Game.Net.Tests/Client/Rollback/RollbackSessionTests.cs`: 9 tests (1 with the ROM).
- `docs/NETPLAY.md` §7.2: an implementation paragraph.

## Decisions
- **The match type.** The session works on `INetMatch` (E5.f), not on `ClassicPrgRom` + a start state as the card suggested.
  The mode adapter (4 pads or 12 bytes) and the commands are shared with the server, so both apply exactly the same code, and the
  logic is tested without the ROM.
- **Prediction.** For another human: the byte of the *newest confirmed step received* (0 before any). For the own human: its own
  input for that step, else the same prediction (which equals what the server does with a late input).
- **When a step is wrong.** A confirmed step "differs" when it has any command or its inputs differ from those used. A step
  simulated after its confirmation arrived is simulated with it (commands included) and never rolled back.
- **Window.** The session holds while `present − confirmed ≥ W + d`, except when the present step is already confirmed (a client
  behind the server catches up without holding).
- **Ring and limits.**
  - The ring holds 64 steps; confirmations more than 64 steps ahead of the edge are ignored (`TooFarAhead`; resync is E5.j).
  - Own inputs are resent from the newest confirmed step received + 1, at most 16 (`Input.MaxPads`).
- **Snapshots.** A snapshot is `SaveState()` (the full snapshot, `SnapshotSize`/`ExtendedSnapshotSize`), as §7.3 requires.
  The card's 0x801 is outdated.

## Verification
- `dotnet test tests/Game.Net.Tests -c Release --filter Rollback`: 9/9 passed.
- `CorrectionRollsBackAndMatchesTruth` (ROM):
  - setup: 2000 steps, 2 humans; confirmations 0-4 steps late, out of order, mixed singles and 8-step messages; every 97th own
    input replaced by the server;
  - result: all 2000 confirmed hashes and the final state equal the offline run (more than 1900 distinct states, more than 300
    re-simulated steps); about 250 ms.
- The fake match: 3 × 3000 steps (d = 0/1, commands every ~25 steps), all equal the truth, with more than 100 rollbacks each.

## Open questions
- The cost of the 2 KiB snapshot allocation per step (GC). A pool can come with E5.i if profiling shows a need.
- Changing the delay d during a session (E5.h hysteresis) is not supported: d is fixed at construction.

## Handoff
- E5.h drives `AddLocalInput` and `TryAdvance` from the step clock; the lead and d are its concern.
- E5.j answers `Desync` with ResyncRequest and loads the server's State (needs a reset method on the session).
- E5.m renders `((ClassicNetMatch)session.Match).Match` after each local step.
