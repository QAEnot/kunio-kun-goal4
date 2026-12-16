# E29.a notes

## Files
- `docs/ADMIN.md` (new): options and files (`--admin-port`, `--admin-token-file`, `--admin-bind`, `deny.txt`, `admin-state.json`,
  precedence), security (loopback + SSH tunnel, bearer token, limiter, Host header check, audit), threads (snapshot, queue, log
  ring), JSON of status/players/log/events, the endpoints with their phases and cards, bans and the admission hook, the CLI, the
  panel's pages, protocol 7 (ServerNotice 0x42, CloseReason 10 Banned / 11 Locked), the HTTP stack choice.
- `docs/NETPLAY.md` §11: link to ADMIN.md.
- Cards adjusted to the doc: E29.d (rename, next game, admission hook), E29.e (Kestrel, Host check, limits), E29.f (deny.txt
  format, the hook), E29.i (0x42 layout, close reasons, cancel).

## Decisions taken here (developer's rules from GROUP.md applied)
- HTTP stack: ASP.NET Core minimal API (Kestrel). Measured self-contained single-file linux-x64, compression on, .NET 8.0.34:
  `HttpListener` app 36.1 MB, `CreateSlimBuilder` app 47.8 MB (+11.8 MB). Kestrel for SSE streaming on both OSes, no http.sys
  URL-ACL issues on Windows, built-in limits.
- Room name changes at once (LobbyState); key rotation applies to new handshakes, so dropped players need the new key to come back.
- Packs and mods are not changed through the API (loaded at process start).

## Open (for later epics)
- Several rooms per process, chat, metrics/Prometheus, a listen-server admin port.

## Tests
Docs only; `python scripts/tasks.py --check` clean.
