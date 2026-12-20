# E32.l Completing human kicks during a running reception

## Findings and change

- Reproduced the empty swing for all three actions in the E32.k isolated reception. With contact height 10, Right held, the failing one-based input steps included 11–13 for a tapped B and a tapped A, and 8–10 for a held A. A turn on step 13 can also leave $09 or $0A queued for a step while $0F starts.
- `ClassicBallCarry.Juggle` still computes the full arc and runs the normal contact search. At expiry (step 14) Hack can settle the unchanged, still-owned $15 into ordinary carry $03. A new contact on that step takes priority. The usual carrier check, animation command $F0, aim and held-pass rules remain in charge. The fix neither fires a second action nor grants a protected period.
- `Flow/T358Skills.FinishingJuggle` covers the human swing ($09 or $0A), a queued kick during ground movement and the A/B partner window. The last case reads the player's own gesture record in twelve-player matches. It does not consume the gesture, so the existing A+B detection still runs. With no kick input the juggle expires as before and can repeat. The AI and Original use the old expiry rule.
- `SimulationVersion` 7 and its golden test. No snapshot or protocol layout changes. The reference match without Hack keeps its hash. Clients and server need matching simulation versions.
- Updated `docs/SKILLS.ru.md` and `docs/DECISIONS.md`.

## Verification

- `ReceptionTests` checks the resulting kick event in 3,150 Hack combinations (five heights × nine directions including neutral × 14 input offsets × five button/hold scripts). A held A with no direction remains a ground pass. The original timing sweep and differential calls still run.
- Additional coverage includes the repeat without input, an airborne interception on expiry, a tackle after expiry, a nonresident player's last-step inputs and another human using the shared slot, and matching per-step hashes after snapshot restore.
- Card filters passed 106/106 Game.Core.Tests and 81/81 Game.Net.Tests. Board check and git diff --check passed.
- These are controlled simulations. No manual match against a remote player or visual review of the landing transition.

## Done when
- [x] Human shots, passes and pass-shots verified with ordinary running reception and interceptions.
- [x] Filtered verification completed. Final build and smoke via the project task runner.
