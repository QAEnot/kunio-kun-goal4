# E30.a NOTES

## Files
- `docs/UPDATES.md` (new): the whole design.
- `tasks/E30-updates-spectators/GROUP.md`: the proposal replaced by "Design" (signing dropped), leaves fixed.
- Cards E30.b-k created (60 m each).

## The developer's request and answers (full text)
Developer, 2026-12-16: «подумай над возможностью обновления версий сервера\игры. То есть сервер как мастер система предлагает
обновиться до текущей версии сервера и обменивается данными необходимыми для игры с клиентом. Если игрок не принимает обновление
то может остаться как зритель. Так же надо завести такую роль и добавить возможность смотреть за игрой. Возможно потребуется
дорисовать экранов ожидания, например на время раздевалок нужна какая-то анимированная заглушка.»

### Answers (2026-12-16)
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

## Confirmed (measured 2026-12-17)
- Release zips `artifacts/release/kunio-20261215-a127777.zip` → `kunio-20261216-47bddd0.zip`: the client folder `game/` is 214
  files, 302 MB raw / 112 MB deflated; `KunioTeamEditor.exe` is byte-identical to `Kunio.exe` (109.5 MB, 38.2 MB deflated), so
  the client alone is ≈ 192 MB raw / 74 MB deflated, the editor adds its 0.04 MB .pck.
- Between the two days only 8 client files changed (the .pck files and `Kunio.Client.dll`, `Kunio.Game.{Audio,Content,Core,Net,
  Presentation}.dll`): 1.6 MB raw, 0.6 MB deflated. So updates by file hash are cheap; a full download is the exception.
- The server is a single-file exe (35.6 MB, 30.2 MB deflated), changed whole each build.
- The client package was measured from the release zips, not by a fresh `Export-Client.ps1` run (same export path).
- Protocol 7 is taken by E29.i (merged): this epic is protocol 8.
- `user://` (settings, replays, teams) is per project name, shared by all installed versions; `packs/` and `mods/` sit next to the exe.

## Decisions taken in the design (to confirm with the developer)
- "Playing needs the room's version" read strictly: the game version must be equal to play; same protocol and simulation with
  another game version gives a full spectator. Alternative: allow play when protocol, simulation and content match.
- Transfers after Auth only (a private room gives nothing to strangers); a quarter of `--update-rate` during a match.
- The root client starts the newest installed version unless the player chose another (Settings → «Версии»).
- A stop-and-wait transfer like ModChunk would give ≈ 80 KB/s at 50 ms RTT: the package transfer keeps 32 requests in flight.

## Tests
- `python scripts/tasks.py --check` (see the commit).

## Handoff
E30.b first (protocol), then c/d (spectators) and f/g/h/i (updates) in parallel lines; e (waiting screen) is independent.
