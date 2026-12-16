# E29.g notes

## Done
- `src/Game.Server/Admin/Web/`: `index.html`, `style.css`, `i18n.js` (RU/EN), `app.js`; embedded as `web/<name>` resources
  (csproj `EmbeddedResource`), served by `AdminHost.Page` at `/` and `/<file>` (html/js/css only; others 404) without a token.
- Every answer: `Cache-Control: no-store`, `Content-Security-Policy: default-src 'self'; frame-ancestors 'none'; base-uri 'none';
  form-action 'self'`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`. No inline script or style.
- `app.js`: token login (checked with GET /api/status; 401/421/429 messages), kept in `sessionStorage`; `fetch` streaming of
  `/api/events` (reconnects after 2 s; "на связи"/"нет связи" badge), the log from `/api/log` merged by seq (≤ 2000 lines,
  filter, stays at the bottom when scrolled there). Status cards: room (name, id, phase in the game's terms, lock, counts,
  host, teams with captains, series), server (version, protocol, content, gameplay hash, uptime, port, allowlist, bans),
  match (state: playing/paused/break/team waits, half, clock m:ss, score, step, late inputs, resyncs). Players table: id,
  name with host/captain marks, IP, number, side/position (keeper), role, health (kept slot: time left, waiting to join), RTT,
  data match. All data through `textContent`.
- Language: RU by default, EN switch kept in `localStorage`.
- Test `AdminWebServesThePanelWithoutAToken`; `AdminWebDemo` runs a demo host on 127.0.0.1:7790 only with
  `KUNIO_PANEL_DEMO=<seconds>` (screenshot below: headless Chrome through CDP, the token put into sessionStorage).

![panel](panel-ru.png)

(Demo room on the memory network: its clients send no PeerInfo, hence "Данные: другие" and the empty content line.)

## Found
- The system `dotnet` here has ASP.NET Core 10/11 only; tests need `.tools/dotnet` (task.py does that). A framework-dependent
  server build needs the ASP.NET Core 8 runtime: E29.k (deploy docs, Dockerfile base image) must say so; the self-contained
  build carries it.

## Tests
`Game.Server.Tests "Admin"` 13/13 (with the earlier ones); `node --check` of both scripts.
