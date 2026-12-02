# E14.n notes

## Where the half time is (confirmed)
A match with rules (E13.d) already skipped the original's 02/04 menu: after the half-time scoreboard 07:C91A would open 02/04
(`$58` = 2, `$59` = 4, `$0559` already the next half); `MatchRules.AfterScreen` ran the menu's exit (05:929B: C335 conditions, BB84
second-half setup, far $1F, team stats) at once and flagged `HalfBreak`.

## The held break
`MatchRules(config, holdsBreaks: true)` stops before that exit: the RAM stays at 02/04's entry and a step there throws
(`InvalidOperationException`). The host writes the half settings as 02/07 writes them (`MatchRules.WriteLineup`: the formation
`$0530` + side, the characters `$0532` + side + 2 × position) and calls `EndBreak`, which runs the exit. Ended without changes, the
second half is RAM-equal to the not-held break for 1500 random-pad steps (`HeldBreakTests`). The flag is in snapshots (bit 2).
Netplay: ending the break is like an input, all peers must do it before the same step (E7).

## The client
`MatchRunner` holds the breaks when the config has a human captain; at a held break the frame source waits in
`KunioSession.HeldMatch`, the locker room opens (half `$0559` + 1) for each captain, and when the last one chooses В игру the
human teams' line-ups of the config go into the match (`LockerRoomView.EndBreak`) and the match scene takes it back.

## Found
The original's team logic switches the formation of some team types itself during play (03:A2xx: `$0530` bits 0-1 to 1 or 2,
types 6, $0E, 9, $0A, $0B), so a formation written at the break may change in play. That is the original's behaviour; not changed.

## Open
- The locker room's "Погода" (E14.h.4) and "Музыка" (E14.h.5).
- The audio player is new after the break (the synth state starts over); the kickoff restarts the music anyway.
