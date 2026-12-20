# E32.n Online ball carrier input

## Findings and changes

- In open play the pad poll precedes team target selection and ball contact. A loose ball placed at player 0's feet with target 2 still selected for team 0 reproduces the issue. On the first poll after pickup, $04D6 is 0, $0492 bit 6 is set and the low nibble of $067A is still 2. A or B pressed during pickup and released on that poll produced $11 in both skill modes. The offline control still does so.
- In ClassicPadRouter, the online field carrier takes context 2 before the stale target can select context 3 (04:B529). Ground A and B now reach $0A and $09. An index in $04D6 alone can also mean the last toucher of a loose ball, so possession must be active. Keeper and scripted control branches retain their order.
- In the supplied ROM, the field contact category for player move $11 is 5 (06:B097 + 2 * $11). The normal collision step verified that this move can take the ball. ClassicBallContact ends a human call at pickup and resets its pose in that step. It discards a pending call and clears queued locomotion on interruption so the first tap can register. High receptions still start normally. A call completed before possession is not replayed as a kick.
- MatchRules.ForNetplay is used by ClassicNetMatch.Create and Godot NetMatchRunner. Both skill modes, both pad layouts, dedicated and listen servers use the same rule. Offline defaults are unchanged. SimulationVersion and SimulationVersionTests now use 9. Snapshot and protocol formats are unchanged. See docs/DECISIONS.md and docs/NETPLAY.md.

## Verification

- OwnerInputTests covers pickup with a pending tap, shot/pass/pass-shot events, the previous toucher without possession, a shared slot, and receiving during an active call on low and high balls. ClassicNetMatchTests restores a network snapshot and compares both peers' hashes for 12 steps through a shot.
- Passed 140/140 Game.Core.Tests including the ROM input comparisons, reception, skills, human controls, passes and simulation version. Passed 102/102 Game.Net.Tests including ClassicNetMatchTests, MessageCodecTests, ResyncTests, RollbackSessionTests and HandshakeTests. Board and whitespace checks passed.
- Follow-up for play feel: try a contested pickup in a live match with latency. Automated tests use controlled simulation inputs.

## Done when
- [x] The online carrier's first kick or pass wins over a stale team target.
- [x] Both skill modes, offline behaviour and commands without possession are covered.
