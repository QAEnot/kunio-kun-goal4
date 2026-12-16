# E29.c notes

## Done
- `src/Game.Net/Server/Admin/AdminAction.cs`: `AdminAction` (factories Kick(id, reason), SetHost(id), SetCaptain(id, side),
  ToList(id), FreeSlot(number); `ToString` is the audit text) and `AdminActionKind`. A class, not records (netstandard2.1, C# 8).
- `ServerCore.Admin(AdminAction)` → "" applied, else the reason; an applied action logs `admin: <action>`.
- Lobby operator methods (same rule code paths as the players'):
  - `Kick(id)`: `Leave` + `Kicked` (ServerCore.OnKicked: Leave(Kicked), the session forgotten). In a match ServerCore also
    drops the number's health, so the AI takes the position at once (the host's LobbyAction.Kick waits for the 5 s timeout).
  - `MakeCaptain(id, side)`: any phase but Match. A placed player becomes captain of its side (outside the Room the config
    captain changes, as GiveCaptaincy). A list player in the Room swaps with the captain of `side` (required: "a list player
    needs a side"). Refusals: no such player, not in a match, already the captain, not in a team, different game data,
    the side has no captain.
  - `ToList(id)`: `Unplace` (Room: position frees, no owed pick; Team select/Tactics: back to the Room; Match/Result: the
    number stays empty, captain succeeded) and, in a match, the health dropped (AI plays). Refusal: not placed.
- `FreeSlot(number)`: Match/Result only; forgets the dropped session that keeps the number; a reconnect with its token gets
  Reject(NotAllowed) "no slot is kept for this token".
- SetHost is idempotent (no refusal for the current host).

## Behaviour to know
- When the last player holding a number leaves (to the list, kick, quit), §10 holds the match ("no human connected: the
  match waits"), and the health updates stop until somebody comes back (existing rule; `EverybodyGone` runs before
  `UpdateHealth`).

## Handoff
- E29.e: `POST /api/players/{id}/captain` takes an optional body `{ "side": 0|1 }` (needed for a list player in the Room).
  docs/ADMIN.md §5 updated on main.

## Tests
`AdminPlayer|Lobby|Reconnect` 37/37 (AdminPlayerActionTests: Room actions and refusals, Match kick/to-list, free slot).
