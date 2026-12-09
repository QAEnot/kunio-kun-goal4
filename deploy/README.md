# Dedicated server: deploy guide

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

Each is one self-contained file (~35 MB, no .NET install needed; the `.pdb` files next to it are optional). Docker builds its own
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

The unit runs the server as a throwaway user with a read-only system; it restarts it after a crash.

## 4. Docker

```
docker build -f deploy/Dockerfile -t kunio-server .                         # from the repository root
docker run -d --name kunio --restart unless-stopped -p 7777:7777/udp \
    -v /srv/kunio:/data:ro kunio-server                                     # /srv/kunio holds key.txt and packs/classic
docker run ... kunio-server --config server.conf                            # options after the image name
docker kill -s HUP kunio                                                    # re-read the allowlist
docker logs -f kunio
```

## 5. Windows

Run `Kunio.Game.Server.exe host --config server.conf` in a console (Ctrl+C stops it), or register it as a service with a tool such
as NSSM. The allowlist reloads when its file changes (there is no SIGHUP on Windows).

## 6. Check from a player's machine

```
Kunio.Game.Server probe --host <server address> --port 7777 --key-file key.txt --pack packs/classic
```

prints `welcomed by ...: room 1 '<name>' ...` and `the pack's gameplay hash is the server's`. `no answer` means the server is down,
the port is closed or your address is not in the allowlist; `BadKey` means another key; `another gameplay hash` means another pack.

## Options

`host --help` lists them: `--port`, `--key-file`, `--allow`, `--max-players`, `--pack`, `--mods`, `--admin`, `--name`, `--log`,
`--config`. Exit codes: 0 stopped, 1 cannot start (key, pack, port or allowlist), 2 bad arguments.

- **Allowlist**: one IPv4 or IPv6 address or CIDR network per line (`203.0.113.7`, `198.51.100.0/24`, `2001:db8::/32`), `#`
  comments. Without it everybody may try the key (3 wrong keys a minute per address, then refused for a while). A list that does
  not parse on reload is ignored and the previous one stays (the log says why).
- **Admin**: the player who joins with this name is the host (settings, kicks, start). Anyone with the key may type the name: it
  orders the room, it does not secure it.
- **When everybody leaves** a running match for 5 minutes the room closes and a fresh room opens on the same port.
- The log never contains the room key.
