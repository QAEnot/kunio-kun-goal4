# E13.f notes

Files: `src/Game.Core/Flow/PauseFlow.cs` (new), `ClassicStepState.Pause`, hook in `ClassicMatchStep.Play`, `ClassicMatch` (`Pause`, `ReleasePause`,
snapshot one byte longer), `tests/Game.Core.Tests/Flow/PauseFlowTests.cs`.

Rules (match with `MatchRules` only; without them the original's pause): Start of any of the four pads pauses play; only that pad resumes; then 64 steps of
countdown, digits 4-3-2-1 of 16 steps each, with $5C bit 7 still set; further Starts are ignored; music resumes when play does. The player who paused is gone
-> `ReleasePause()` (all peers at the same step): any pad resumes; the host lets only the captains' Start through.
A match with rules has no debug stop on pad 3's Select (07:CEA0): the pad is a player's.

Confirmed: owner-only resume, 64 steps, digits by counter / 16 (T358 runs p_10, p_11, E12.d). Snapshots and hashes carry the pause; hashes of unpaused matches
are unchanged.
Our choices, not seen in T358: what Start does during the countdown (nothing), when the music returns.
Duration: 64 logic steps are about 3.2 s here; T358 showed about 250 frames (4.2 s) in `T358Machine`, whose steps took four frames.

Not done: the HUD text "Pause" + player and the digit (E14.f); holding SELECT 10 s on the pause to give a player to the AI (plan; E6).
