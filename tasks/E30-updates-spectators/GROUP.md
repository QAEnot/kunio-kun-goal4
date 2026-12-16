---
id: E30
title: "Netplay versions: the server offers its version; spectator role; waiting screens"
depends: E5, E24
---

# E30. Versions and updates through the server, the spectator role, waiting screens

Developer, 2026-12-16: «подумай над возможностью обновления версий сервера\игры. То есть сервер как мастер система предлагает
обновиться до текущей версии сервера и обменивается данными необходимыми для игры с клиентом. Если игрок не принимает обновление
то может остаться как зритель. Так же надо завести такую роль и добавить возможность смотреть за игрой. Возможно потребуется
дорисовать экранов ожидания, например на время раздевалок нужна какая-то анимированная заглушка.»

## What exists
- Hello carries protocol (6) and game version (0.1.1); any difference → `Reject(VersionMismatch)` and the client is out.
- Content already flows from the server: mods by ModList/ModRequest/ModChunk (E7.w, SHA-256 checked, data only). The base pack is
  never sent (built from each player's ROM; decision 2026-11-18/19). A client with another gameplay hash stays as a watcher
  ("net.hash_mismatch", "draft.own_other_pack").
- Spectators exist in the protocol (authenticated, no human number, get Confirmed, render the confirmed state; players left in the
  draft list watch). There is no way to *choose* to watch, no spectator count limit, and no dedicated waiting screens: a non-captain
  sees the captains' screens read-only ("Ждём капитанов").

## Developer's answers (2026-12-16)
1. Older versions too: yes. A newer client joining an older server is offered the server's version; versions live side by side
   (`versions/<v>/`), the client starts the one the room needs.
2. Package source: the game server itself.
3. Signing (2026-12-16): «Я не хочу завязываться только на себе как на поставщике. Это прежде всего достояние сообщества. Нужно
   подумать как можно реализовать систему обновления достаточно безопасно, но при этом не усложняя ux.» Then: «Давай пока не
   будем усложнять с ключами, вынесем на будущее. Пока что я раздаю архивы и там наверняка уже будут мои же ключи. Так что на
   этом этапе защищаться не будем.» **No signing now.** The package manifest (file list + SHA-256, checked on arrival) keeps an
   optional signatures field so the deferred trust model (community publishers with threshold keys, servers as mirrors, forks
   trusted once) can be added later without a format change. Mods stay data only (a whitelist of file kinds) regardless.
4. «Предлагать обновить всё, но игрок должен иметь возможность обновить то что посчитает нужным»: the offer lists the components
   (game client, team editor, dedicated server), each a separate package; the player ticks what to take. Playing needs the
   client of the room's version; without it the player watches.
5. Info spectator for another simulation version: enough for now, «но заложиться под возможные изменения»: RoomInfo is an
   extensible, versioned record (fields with ids and lengths, unknown ones skipped) so a richer view can be added later.
6. 16 spectators by default; a spectator may move into the draft list when the versions (and the gameplay hash) match.
7. Waiting screen: «Анимации как в раздевалке справа и слева. Справа отзеркалено. По середине на месте крутится мячик (будет
   нашим лоадером) выше мячика текст "Команды в раздевалках делают что то важное". Текст выровнен по центру и подогнать так что
   бы не накладывался на спрайты других элементов.» The locker room figures (`LockerRoomScreen.Figures`: coach D0/D1, captain
   D2/D3, E18.j) on the left and mirrored on the right; the ball spinning in place in the middle (the ball's sprite frames,
   `BallSprite`); the text centred above the ball, laid out so it never overlaps the sprites. The same ball is the loader of
   downloads (mods, updates) with a progress line.

## Proposal (E30.a turns it into docs/UPDATES.md after the developer's answers; E30.b writes the NETPLAY.md part)
1. **Three layers of "version"**: client code (game version), protocol, content (gameplay hash). Content is already handled (E7.w).
   This epic adds code updates and a stable entry point.
2. **Frozen handshake floor**: from protocol 7 on, Hello / Reject / a new **UpdateOffer** keep their layout forever, so any later
   client can always be told "this server runs version X, here is the update".
3. **Code updates are signed by the developer**, not by the server: the release script signs a manifest (file list + SHA-256) with
   the developer's private key (ECDSA P-256, built into .NET, no new dependency); the client has the public key compiled in and
   refuses anything else. A server operator can only relay an official build, never push own code. The server holds the signed
   package of its own version (`--update <dir>`) and sends it in chunks over the game connection (as ModChunk, resumable), so no
   extra port or website is needed.
4. **Applying**: a running game cannot replace its own files. A small `Kunio.Updater` exe (part of the release) waits for the game
   to exit, installs the new version next to the old one (`versions/<v>/`, the old kept for rollback), and starts it with
   `--join <address>` so the player returns to the room. Settings, packs, teams and replays are user data and stay.
5. **Declined update → spectator**. The catch: an old client cannot always *simulate* the new match. Proposed tiers:
   - same simulation (only UI/client changed: a separate "simulation version" in Hello) → full spectator, watches the match;
   - different simulation → **info spectator**: a frozen minimal RoomInfo message (teams, score, clock, half, player names, phase)
     shown on a waiting screen, no match picture.
6. **Spectator role**: Join screen "Играть / Смотреть"; in the lobby "В зрители / В список"; spectators are not in the draft list;
   `--max-spectators` separate from players; joining during a match as a spectator (Start + State); a spectator badge; no pause.
7. **Waiting screens**: animated placeholders for whoever waits (team select by captains, locker room, held break, waiting for the
   start, downloading mods or an update with a progress bar): characters' sprites from the pack (built at run time, as the
   E19.j frame), status text in the game's font.

## Leaves (provisional; E30.a fixes them)
- E30.a design and the developer's answers (needs user).
- E30.b protocol: frozen handshake floor, UpdateOffer, simulation version, spectator role in Hello/LobbyState/Players.
- E30.c server: spectator role (choice, limit, join mid-match, to list / to spectators).
- E30.d client: spectator flow (join choice, lobby, match view with names and badge).
- E30.e client: animated waiting screens (team select, locker room, break, start, downloads).
- E30.f release signing: manifest + signature in `Build-Release.ps1`, public key in the client, verification tests.
- E30.g server: `--update <dir>`, UpdateOffer and package transfer.
- E30.h client: offer dialog, download with progress, verification, staging.
- E30.i `Kunio.Updater`: install side by side, restart and rejoin, rollback.
- E30.j info spectator for another simulation version (frozen RoomInfo).
- E30.k smoke: an old-version bot gets the offer, declines (spectates), a second accepts (update staged and verified).
