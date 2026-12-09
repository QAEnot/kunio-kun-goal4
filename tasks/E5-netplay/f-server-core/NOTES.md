# E5.f Server core: notes

## Files
- `src/Game.Net/Server/StepClock.cs`: the exact step clock of NETPLAY §6, using `NesClock`'s units (1/600 988 µs, a frame = 10¹⁰
  units; the code is copied, not referenced). Provides `Advance(frames)` after each step and `Rebase(now)` for a held break.
- `src/Game.Net/Server/ServerCore.cs`: the server core.
  - Ties together the handshake (E5.d), the lobby (E5.e), Players/LobbyState broadcasts and Start.
  - Runs the input arbiter, the Confirmed broadcast with redundancy and hashes, server commands (`Schedule`) and held breaks.
  - Handles kicks: Leave(Kicked), then a 1 s linger before the disconnect.
- `src/Game.Net/Server/ServerOptions.cs`: the key, the version, the gameplay hash and the clock.
  - The match factory: `ClassicNetMatch.Create`, or a capture state on a development server.
  - Timing settings: `StartDelayMs` (3 s) and `BreakLimitMs` (2 min).
- `src/Game.Net/Simulation/` (shared with the client rollback, E5.g):
  - `INetMatch`: the match as the netcode sees it. With it, the server tests run without the ROM.
  - `ClassicNetMatch`: a `ClassicMatch` with the §7.1 mode adapter (classic: 4 pads from `MatchStart.PadHumans`; extended: 12
    bytes); command checks and application; the winner, read as in `MatchRunner`.
  - `MatchCommands`: the argument layouts of the four §8 commands.
- `src/Game.Net/Messages`: new message 0x15 `Players` (`PlayerEntry`) for open question 1 of E5.e (approved by the developer
  on 2026-12-09).
- `src/Game.Net/Lobby/Lobby.cs`:
  - `PlayerIds`;
  - `BreakOpen`: line-up edits are allowed in a held break;
  - captain succession in Match/Result (developer 2026-12-09).
- Tests:
  - `tests/Game.Net.Tests/Server/ServerCoreTests.cs`: 11 tests, 1 of them with the ROM;
  - 2 new lobby tests;
  - codec cases for Players.
- Docs:
  - `docs/NETPLAY.md`: the Players row in §3; §5 succession; §6 "Server core" and the break flow; §8 command arguments; §13 the
    break limit;
  - `docs/DECISIONS.md`: the 2026-12-09 entry.

## Decisions
- **Grace D = 3 frames.** Step k is confirmed at due(k) + 3 frames, a constant `GraceFrames`. The spec says "1 step (50 ms)",
  and 3 frames is the match step.
- **Hash semantics.** The hash is that of the state *after* step k, for k = 19, 39, ... It also rides in every later Confirmed
  that still carries k, which makes it redundant like the inputs.
- **Simulate, then send.** The server simulates step k first, then sends Confirmed(k), so the hash of k can travel with k.
- **Prediction.** A missing input becomes the human's last confirmed byte (0 before the first). A number that nobody holds gets
  0 because it never sends. A human who left keeps repeating until E5.k sends SetController(AI).
- **Commands.**
  - A command is checked when it is scheduled. It is checked again at confirmation, after the commands already applied to the
    same step, and dropped if it no longer applies. This way every peer can apply exactly what travels in Confirmed.
  - At most 12 commands per step; the rest wait for the next step.
- **Client command rights in E5.f.**
  - EndBreak from a captain means "ready". The server then builds the real EndBreak from the lobby's line-ups.
  - SwapPositions is allowed for a captain, for their own side, in a pause or a break.
  - ReleasePause and SetController are server-only for now. The human's own SELECT-to-AI request comes with E5.k.
- **EndBreak arguments.** Formation and 6 characters per engine side (14 bytes). The controllers and the captain stay as
  `MatchRules.WriteLineup` leaves them. Changes to controllers in a break would need SetController/Swap, which require E6.
- **Start order.** The match is built *before* the lobby moves to Match: a config the engine cannot start (`NotSupportedException`)
  leaves the lobby in Tactics. Then the server sends LobbyState, then Start. Step 0 is due `StartDelayMs` later.
- **Catch-up.** At most 64 steps per Tick. No frames are dropped: the deadline rule always confirms.

## Verification
- `dotnet test tests/Game.Net.Tests -c Release`: 88/88 passed, including `ServerSimulationMatchesOfflineReplay` with the ROM.
  In that test the server ran 300 steps with random inputs from two clients, one of them often late. Every published hash and the
  final hash equal an offline replay through `ClassicMatch` with the four pads from `PadHumans`.
- `StepClockIsExact`:
  - 60 frames = 998.36 ms;
  - an hour of 3-frame steps (216 000 frames) is due at exactly 3 594 081.75 ms, rounded up to 3 594 082.
- Timing: no step at due(0) + 49 ms, step 0 at + 50 ms, 21 steps after 1 050 ms. A silent client does not slow the steps (40
  steps in 2 s).

## Open questions
- `BreakLimitMs` is 2 min, a placeholder (NETPLAY §13). The developer may choose the value.
- What happens when the factory throws something other than `NotSupportedException` (a bug)? Now it propagates out of `Tick`.
- The dedicated server's `--admin` host (E5.l) is not wired. The first player to join is the host.
- ResyncRequest (E5.j) and Reconnect (E5.k) are logged as "not handled here".

## Handoff
- E5.g (client rollback) should reuse `INetMatch`, `ClassicNetMatch` and `MatchCommands`:
  - apply a step's commands in order before the step;
  - compare the hash of the state after step k.
- E5.h: the clients' clock starts from `Start.StepZeroTimeMs` (server ms) and re-bases after the step that carries EndBreak.
