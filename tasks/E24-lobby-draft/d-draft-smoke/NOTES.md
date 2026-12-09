# E24.d notes

## Files
- `godot/Scripts/Net/NetSmoke.cs`: four clients join in turn ("two" once "one" captains side 0, "three" once "two" captains
  side 1, "four" once "three" is in the list); the own captain drafts on the pad through `DraftScreen` step by step
  (`DraftStep`): Offer (Start on "three", Да) -> Back ("three" gives the captaincy back by request) -> PickThree (A in the list,
  A on the first empty own position) -> WaitFour ("two" picks "four" by requests on its turn) -> Swap ("three" onto position 0,
  the captain takes its place) -> Return ("three" to the list, owed pick 1) -> Owed (picked again, owed 0) -> Reset (Сброс;
  "two" answers Да) -> Redraft -> Done. The own pilot readies only at Done with an empty list (`HoldsOwnPilot` is now computed
  when asked: a flag set on LobbyChanged missed the last change). A press that sends a request waits for the next revision
  (at most 40 frames): a second A on the old state could undo a selection.
- The result line: `draft=ok handover,pick,turns,swap,return,owed,reset,redraft`; any other sequence fails the run.

## Tests
- Netplay smoke 3 runs: `hashes-equal ... kits=picks 0100/0011 clash-held=True refused=True changed=True table=True
  both-clients=True draft=ok handover,pick,turns,swap,return,owed,reset,redraft`; 13-15 refused requests per run (pilots'
  ready while players are left, stale kit edits: expected).
- Client build 0 errors, 0 warnings.

## Handoff
- E22.l (net screens in the game's style: Join and the lobby's plain panel) is next on the netplay line.
