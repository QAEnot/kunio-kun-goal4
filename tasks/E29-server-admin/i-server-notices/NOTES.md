# E29.i notes

- Protocol 7: `ServerNotice` 0x42 (B kind 0 info / 1 shutdown / 2 restart / 3 cancelled, U16 seconds, B length + UTF-8 ≤ 128;
  strict UTF-8, kind range checked), `CloseReason.Banned` 10 and `Locked` 11 (Reject and Leave). NETPLAY.md §3 row, §10 reasons.
- `ServerCore.Notice(kind, seconds, text)` broadcasts to every authenticated peer (players, list, spectators) and logs
  `notice: …`. Admission: `LiveConfig.Admit` → Banned, the lock → Locked (E29.d/E29.f tests updated, ADMIN.md §6).
- `AdminCountdown` (Game.Server/Admin): started/cancelled by the admin actions, ticked by the loop after the queue; notices at the
  start and at 60/30/10/5 s left; at the end `Stop` (HostCommand leaves the loop: "stopping (admin shutdown)", same path as
  SIGTERM) or `Restart` (`core.Shutdown()`, the existing reopen logic opens room N+1). `Running` (volatile record) feeds the
  status `shutdownAt` + `shutdownKind`.
- Endpoints: `POST /api/notice {text}`, `POST /api/shutdown {seconds 0-600, default 60}`, `DELETE /api/shutdown` (404 without a
  countdown), `POST /api/room/restart {seconds}`.
- Client: `NetClient.Notice`, `NoticeAtMs`, `NowMs`, `NoticeReceived`; Godot `NoticeBanner` (CanvasLayer 100, bottom 86 %, below
  the score) in LobbyScreen and NetMatchRunner: info 8 s, countdown computed from the receipt, cancelled 3 s. Close message
  shows `net.reason.banned` / `net.reason.locked`. Texts in ru/en.
- Not done: banner screenshot (needs a running server with the classic pack and a client; left to E29.l smoke).

Tests: Game.Server.Tests "Admin" 18/18 (new AdminNoticeTests: notice to every peer, shutdown countdown + cancel + status, restart
closes the room, marks 45/30/10/5); Game.Net.Tests "MessageCodec|AdminRoom|AdminPlayer|Handshake" passed (codec round-trip,
sizes 5..133, malformed notice, reasons 12 rejected).
