# E29.h notes

Panel (src/Game.Server/Admin/Web): three tabs.
- **Overview**: per-player buttons (kick + reason, ban by IP or name with minutes and reason, host, captain (asks the side for a
  list player), to the list, free a kept slot); room/match buttons under the match card (reset draft, force start, abort, release
  pause, end break, next game, new series). Disabled buttons carry the reason as a tooltip (phase, paused, held break, kept slot).
  The players table is rebuilt only when its data changes, so a click is not lost to the 250 ms snapshots.
- **Settings**: room name / lock / places (PUT /api/room, only changed fields) and the match settings form (every field of
  §4 with MatchConfig's ranges: half 60-600 s step 60, overtime 30-600, humidity step 20, rain/wind 0-4, lightning/tornado 0-3,
  autoban 0-10, enums as selects), disabled outside the Room phase; the browser's own range check stops a bad value.
- **Server**: notice, shutdown / restart countdown (status `shutdownAt` shown, cancel), key rotation, reset admin-state.json,
  bans table with add/remove, allowlist editor (notCovered reported, a bad line shows the 400 message).
- Every destructive action asks `confirm()`; every answer shows a toast (green done / red `Error <status> <code>: <message>`).
- RU/EN: 203 keys each (parity checked with node).

Check (headless Chrome over CDP against the opt-in `AdminWebDemo` host, now with a LiveConfig): host, captain (409 "different game
data" shown: the memory clients have no pack), settings saved, room renamed + locked, notice, shutdown 300 s (status countdown),
ban 10.1.2.0/24 30 min, allowlist saved (notCovered 1, 2, 3) and refused with a bad line, countdown cancelled, kick with a reason;
the log shows each `admin: …` line. Screenshots: overview-en.png, settings-en.png, admin-en.png. Not checked against a real
client with a match (needs the pack; E29.l smoke).
