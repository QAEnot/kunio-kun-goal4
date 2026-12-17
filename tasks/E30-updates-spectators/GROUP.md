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

## Design
`docs/UPDATES.md` (E30.a, 2026-12-17): version layers (game version, protocol 8, new simulation version, content), the frozen
handshake floor with extension tails, components as separate packages with `manifest.json` (no signing now, `signatures` kept),
files by SHA-256 (only changed files travel: a day's client change ≈ 0.6 MB, a full client ≈ 74 MB deflated), transfer with a
rate limit, the spectator role, the info spectator (RoomInfo), the waiting screen, side-by-side install and `Kunio.Updater`, the
deferred trust model.

## Leaves
- E30.b protocol 8: frozen floor, extension tails, Hello extension, new messages, Players spectator bit, `SimulationVersion`.
- E30.c server: spectator role (choice, limits, mid-match join, list ↔ spectators).
- E30.d client: spectator flow (join choice, lobby, badge, match view).
- E30.e client: animated waiting screen (locker room figures, spinning ball loader).
- E30.f release manifests (`Build-Release.ps1`) and `Kunio.Game.Update.PackageManifest`.
- E30.g server: `--update <dir>`, UpdateOffer and package transfer.
- E30.h client: offer dialog, download by hash, progress, verification, staging.
- E30.i `Kunio.Updater`: side by side, restart with `--join`, newest installed start.
- E30.j info spectator (RoomInfo, info screen).
- E30.k smoke.
- E30.l client: the waiting screen where players wait (non-captains in team select and the locker room, held break, the start, mod downloads).
- E30.m client download: request timeout (re-send, stall error, resume) and background inflate.
- E30.n update dialog: stall text and retry label; timeout rule in UPDATES.md §4.
- E30.o netplay smoke: held break with a dropped player, a room mod the client lacks, the Watch overlay.
- E30.p release check: two builds of different versions over real UDP (offer, download, updater, --join, newest start).
- E30.q listen server: deflate the own install only when hosting, offer it to waiting peers when ready.
- E30.r update dialog: the size that will really travel (estimate), `server-*` stays ticked (developer, 2026-12-17).
- E30.s download speed: measure and reach the server's limit.
- E30.t Build-Release.ps1: no wait after a finished export.
- E30.u Watch overlay and download details, remove the empty PrepareOwnUpdates.
- E30.v release: a server with an edited `server.conf` still offers its own packages (`server.default.conf` in the manifests).
