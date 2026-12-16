# E29.f notes

## Done
- `Admin/AdminActions.cs` (partial `AdminHost`): every action endpoint of docs/ADMIN.md §5 except notice/shutdown/restart
  (E29.i). The body is parsed on the HTTP thread, the action runs in the loop through `AdminQueue`; result → HTTP: "" 200
  (`{ok, …extra}`), `invalid: …` 400, no such player/ban/kept slot 404, `kits clash` 409 kitClash, no pause 409 notPaused,
  no allowlist 409 noAllowlist, other refusals 409 refused, no answer 503. Refusals are logged `admin: POST /api/… refused: …`.
- `Admin/AdminSettings.cs`: a settings subset over the room's config (unknown field, wrong type, out-of-range → 400).
- `Banlist.cs`: deny.txt (`ip|name <value> [expires <ISO>] [# reason]`), CIDR and mapped IPv4 through `Allowlist`'s helpers,
  names case-insensitive after trim (one word ≤ 32 bytes), expiry, `Text()`, atomic `Save` (`AtomicFile`: temp + rename).
- `Admin/LiveConfig.cs`: key (rotation writes the key file atomically, `ServerCore.ChangeKey` → `ServerHandshake.Key`;
  the key is never logged), allowlist (PUT needs `--allow`), bans (accept callback: allowlist then IP bans; admission hook:
  name and IP bans → Reject(NotAllowed) until protocol 7; a new ban kicks matching players), expired bans swept once a
  minute, deny.txt reloaded on change (HostSignals watches it with the allowlist), admin-state.json (only fields changed
  through the API: name, maxPlayers, locked, shots; `HostOptions.CommandLine` gives the command line precedence; `locked`
  has no option, so the file always decides it).
- `HostCommand`: bans loaded at start (a bad deny.txt: `cannot start`), the room opens with LiveConfig's name, max players,
  shots and key, `live.Prepare(core)` sets the admission hook and the lock.
- Game.Net: `ServerHandshake.Key` settable, `ServerCore.ChangeKey`. Scope widened in the card for these and HostOptions.
- docs/ADMIN.md: error codes, ban ids are positions, allowlist answers; deploy/server.conf: commented admin lines.

## Tests
`Game.Server.Tests "Admin|Ban"` 12/12: Banlist parse/match/expiry/errors; admin-state round trip and precedence
(conf < state < CLI), reset; endpoint result mapping (404/409/400/200, refused audit line); bans kick + refuse at
admission + delete; key rotation (old key BadKey, new welcomed, key not logged), allowlist PUT bad line refused and file
kept, good → notCovered; PUT /api/room; DELETE /api/state.
