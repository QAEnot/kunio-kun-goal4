# E24.a notes

## Developer's answers (2026-12-09)
- The keeper is a draft position too: 6 positions per side (0-4 field, 5 keeper), up to 6 v 6.
- Side 0's captain picks first (as in Team select).
- A handover to a player of the list swaps them (new captain takes the position, the old one goes to the list).
- Players left in the list when the draft ends are spectators.
- Earlier: a return to the list gives that captain one extra pick.

## Files
- `docs/NETPLAY.md`: §1 (numbers come from the draft), §3 (LobbyState gets the Draft block, LobbyRequest protocol 3 action
  table, Hello protocol 3), §4 (a mismatched client cannot be placed), §5 (Room row, numbers from positions, the draft rules:
  places, captains, selection, placing, turns and owed picks, ready, reset, joins and leaves, gameplay hash, after the draft).
- `docs/DECISIONS.md`: the draft line gets the answers and a link to §5.

## Design choices made here (not asked; change if the developer objects)
- Numbers: the k-th occupied position of side t (by index) holds 2k + 1 + t; it is the position's controller. Pure function of
  the draft, recomputed on every change.
- Placing from the list onto an occupied position is refused; inside the own team a place swaps.
- Owed picks can be used at any time and do not move the turn; the turn skips a full side or a side without a captain.
- Draft-ready needs: no placeable player left in the list, or the own team full; any own-team change clears it.
- Reset keeps the captains at position 0; a draft change before the answer cancels the request; without a second captain
  the reset is immediate.
- LobbyRequest keeps its 4-byte layout (action, a, b); actions 3-7 keep their numbers, 1/2 become Select/Place, 8-10 new.
- LobbyState keeps the 12 slots (ready/captain flags are still used in Team select and Tactics) and appends the Draft block
  (21 + n bytes).
- Result → Room keeps the teams for the next draft.

## Check
Read-through: every point of GROUP.md maps to a rule in §5 and a request in §3 (handover = 5, pick = 1+2, rearrange = 1+2,
return = 8, ready = 3/4, reset = 9/10; selection state and owed picks in the Draft block).

## Handoff
- E24.b: `Lobby` draft state and rules, `LobbyState` Draft block, `LobbyRequest` actions, `Hello.CurrentProtocol = 3`, tests per
  rule above; `LobbyPilot` must learn the draft (the smoke and tests use it).
