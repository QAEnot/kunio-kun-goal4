# Dedicated server: deploy guide

Direct play requires a DTLS-capable client and server. Upgrade legacy installations manually on both
sides and use a strong unique room key. Remove legacy `admin <name>` lines from server.conf and
`--admin <name>` arguments. The first player hosts initially. Use the authenticated CLI commands
`admin players` and `admin host <id>` to change the host. Keep the API on loopback.


The dedicated server (`Kunio.Game.Server host`, `docs/NETPLAY.md` §11) runs one netplay room on a UDP port. Players need its
address, the port and the room key. It is meant for any small VDS: measured about 70 MB RAM with an open room (Windows build); the
network plan is about 30 KB/s upload with 12 players (`docs/NETPLAY.md` §3).

You need three things on the server:

| What | Default | Notes |
|---|---|---|
| The server build | — | a single file for Linux x64 or Windows x64, or the Docker image |
| `key.txt` | next to the config | its first line is the room key (any text); tell it to your players, never publish it |
| The content pack | `packs/classic` | built from **your own** ROM with the game's pack tool (it is never part of the server build or the image); every player needs the same pack and mods |

Optional: `allow.txt` (an IP allowlist), `server.conf` (all options in one file, see [server.conf](server.conf)).

## 1. Build

On a machine with the repository and the .NET 8 SDK:

```
dotnet publish src/Game.Server -c Release -r linux-x64 -o out/linux-x64     # Linux: out/linux-x64/Kunio.Game.Server
dotnet publish src/Game.Server -c Release -r win-x64   -o out/win-x64       # Windows: out/win-x64/Kunio.Game.Server.exe
```

Each is one self-contained file (~48 MB with the admin API's ASP.NET Core, no .NET install needed; the `.pdb` files next to it are optional). Docker builds its own
(section 4).

## 2. Prepare the folder

```
/opt/kunio/
  Kunio.Game.Server        # the build
  server.conf              # copy of deploy/server.conf, edited
  key.txt                  # the room key on the first line
  allow.txt                # optional
  packs/classic/           # the content pack (manifest.json and its files)
```

Open the UDP port (default 7777) in the firewall, e.g. `sudo ufw allow 7777/udp`.

Try it: `./Kunio.Game.Server host --config server.conf`. It prints the pack's gameplay hash and `listening on UDP 7777`.

## 3. Run as a service (Linux, systemd)

```
sudo cp deploy/kunio-server.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now kunio-server
journalctl -u kunio-server -f            # the log
sudo systemctl reload kunio-server       # re-read allow.txt (SIGHUP); editing the file also reloads it
sudo systemctl stop kunio-server         # players get "server shutdown"
```

The unit runs the server as the system user `kunio` (create it and give it `/opt/kunio`, see the unit's comments) with a
read-only system except that folder; it restarts it after a crash.

## 4. Docker

```
docker build -f deploy/Dockerfile -t kunio-server .                         # from the repository root
docker run -d --name kunio --restart unless-stopped -p 7777:7777/udp \
    -v /srv/kunio:/data:ro kunio-server                                     # /srv/kunio holds key.txt and packs/classic
docker run ... kunio-server --config server.conf                            # options after the image name
docker kill -s HUP kunio                                                    # re-read the allowlist
docker logs -f kunio
```

With the admin panel (section 7) the mounted folder must be writable by the image's user (uid 1654) and the admin port is
published on the host's loopback only; inside the container it binds 0.0.0.0, otherwise Docker cannot forward to it:

```
sudo chown -R 1654 /srv/kunio && sudo chmod 700 /srv/kunio
docker run -d --name kunio --restart unless-stopped -p 7777:7777/udp -p 127.0.0.1:7780:7780 \
    -v /srv/kunio:/data kunio-server --admin-port 7780 --admin-bind 0.0.0.0
docker exec kunio dotnet /app/Kunio.Game.Server.dll admin status            # the CLI inside the container
```

The image is based on `mcr.microsoft.com/dotnet/aspnet:8.0` (the admin API needs ASP.NET Core).

## 5. Windows

Run `Kunio.Game.Server.exe host --config server.conf` in a console (Ctrl+C stops it), or register it as a service with a tool such
as NSSM. The allowlist reloads when its file changes (there is no SIGHUP on Windows).

## 6. Check from a player's machine

```
Kunio.Game.Server probe --host <server address> --port 7777 --key-file key.txt --pack packs/classic
```

prints `welcomed by ...: room 1 '<name>' ...` and `the pack's gameplay hash is the server's`. `no answer` means the server is down,
the port is closed or your address is not in the allowlist; `BadKey` means another key; `another gameplay hash` means another pack.

## 7. Admin panel and CLI (E29, docs/ADMIN.md)

Turn it on with `admin-port 7780` in `server.conf` (or `--admin-port 7780`). The server then listens on **127.0.0.1:7780 only**
(TCP) and creates `admin-token.txt` next to `server.conf` with a random token (owner-only; never logged, change it by editing
the file and restarting). Bans (`deny.txt`) and live changes (`admin-state.json`) are kept in the same folder, so it must be
writable by the server's user (section 3 / the unit's comments; Docker: section 4).

**Never open the admin port in the firewall** and never publish it beyond loopback (`-p 127.0.0.1:7780:7780` in Docker). Reach
it through SSH:

```
ssh -N -L 7780:127.0.0.1:7780 user@your-vds        # Linux, macOS, Windows 10+ (built-in OpenSSH client)
```

then open `http://127.0.0.1:7780/` at home and paste the token (the first line of `admin-token.txt`; `cat` it over SSH).
PuTTY: Connection → SSH → Tunnels, source port `7780`, destination `127.0.0.1:7780`, Add, then open the session. The panel
checks the Host header: use `127.0.0.1` or `localhost`, not the server's name.

CLI on the server (same API, reads the port and the token file from `server.conf`):

```
./Kunio.Game.Server admin --config server.conf status
./Kunio.Game.Server admin --config server.conf players
./Kunio.Game.Server admin --config server.conf kick Вася "flood"
./Kunio.Game.Server admin --config server.conf say "Restart at 20:00"
./Kunio.Game.Server admin --config server.conf shutdown 300         # countdown to the players, then stops (systemd restarts it only on failure)
./Kunio.Game.Server admin --config server.conf log -f
```

`admin --help` lists every command; exit codes 0 ok, 1 refused, 2 bad arguments, 3 not reachable or wrong token.

## Options

`host --help` lists them: `--port`, `--key-file`, `--allow`, `--max-players`, `--pack`, `--mods`, `--name`, `--log`,
`--config`, `--admin-port`, `--admin-token-file`, `--admin-bind`, `--max-spectators`, `--update`, `--update-rate`. Exit codes: 0 stopped, 1 cannot start (key, pack, port or allowlist), 2 bad arguments.

- **Allowlist**: one IPv4 or IPv6 address or CIDR network per line (`203.0.113.7`, `198.51.100.0/24`, `2001:db8::/32`), `#`
  comments. Without it everybody may try the key (3 wrong keys a minute per address, then refused for a while). A list that does
  not parse on reload is ignored and the previous one stays (the log says why).
- **Update** (E30.g, docs/UPDATES.md §4): `--update <dir>` names an unpacked release (its `game/` and `server/` folders with
  their manifests). A client of another version is offered its client, editor and the server for its platform; files are checked
  and compressed once at start (≈ 135 MB in a temp folder for a full release). `--update-rate` (MB/s, default 4) caps all
  downloads together, a quarter of it while a match is played.
- **Admin**: the player who joins with this name is the host (settings, kicks, start). Anyone with the key may type the name: it
  orders the room, it does not secure it.
- **When everybody leaves** a running match for 5 minutes the room closes and a fresh room opens on the same port.
- The log never contains the room key.
