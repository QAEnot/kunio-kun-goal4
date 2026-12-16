# E29.k notes

- `deploy/server.conf`: `admin-port`, `admin-token-file`, `admin-bind` commented lines (the first two came with E29.e/f).
- `deploy/Dockerfile`: runtime base changed to `mcr.microsoft.com/dotnet/aspnet:8.0` (the framework-dependent publish needs ASP.NET
  Core since E29.e; the old `runtime:8.0` image would fail at start with a missing Microsoft.AspNetCore.App). `EXPOSE 7780/tcp`,
  run example with `-p 127.0.0.1:7780:7780 … --admin-port 7780 --admin-bind 0.0.0.0` and a writable `/data` (uid 1654).
- `deploy/kunio-server.service`: `DynamicUser=yes` replaced by a system user `kunio` owning `/opt/kunio` (`ReadWritePaths`,
  `UMask=0077`): the admin API writes admin-token.txt, deny.txt, admin-state.json and the rotated key next to server.conf, which
  `ProtectSystem=strict` + a dynamic user made impossible. Install commands in the unit's comments.
- `deploy/README.md` §7 (panel, token, SSH tunnel OpenSSH/PuTTY, never open the port, CLI), Docker admin example, size ~48 MB.
- `deploy/release/README.ru.txt`: «Панель администратора сервера» (Build-Release already copies it as README.txt and
  deploy/README.md as server/DEPLOY.md, so the script needs no change).

Not verified here: `docker build` (no Docker on this machine); a localhost tunnel dry run (OpenSSH client 9.1 present, no sshd
service on Windows). Expected dry run on a Linux box: `host --config server.conf` with `admin-port 7780`, then
`ssh -N -L 7781:127.0.0.1:7780 localhost` and `curl -H "Authorization: Bearer $(head -1 admin-token.txt)" http://127.0.0.1:7781/api/status`
answers the status; `curl http://127.0.0.1:7781/api/status` without the token answers 401. Left to E29.l / the first VDS deploy.
