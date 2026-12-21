# Задачи и прогресс

Сгенерировано `python scripts/tasks.py` из `tasks/**/TASK.md` и `GROUP.md`; руками не править.
Правила работы агентов — [tasks/README.md](tasks/README.md).

Готово 502 из 503 листовых задач (отложенные не считаются). Свободны и готовы к старту: 1.

Статусы: ✅ готово · ◐ в работе · ☐ не начато · ⛔ заблокировано · ⏸ отложено · ▶ можно брать.

| ID | Задача | Статус | Оценка | Зависит от | Исполнитель |
| --- | --- | --- | --- | --- | --- |
| E1 | **[Core simulation of a complete match (headless)](tasks/E1-core-match/GROUP.md)** | ✅ |  |  |  |
| E1.1 | &nbsp;&nbsp;&nbsp;&nbsp;**[Movement dispatch registry (removes shared edit points)](tasks/E1-core-match/E1.1-dispatch-registry/GROUP.md)** | ✅ |  |  |  |
| E1.1.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Player movement registry in Core](tasks/E1-core-match/E1.1-dispatch-registry/a-player-registry/TASK.md) | ✅ | 60m |  |  |
| E1.1.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball movement registry in Core](tasks/E1-core-match/E1.1-dispatch-registry/b-ball-registry/TASK.md) | ✅ | 45m | E1.1.a |  |
| E1.1.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Registry-driven handler tests](tasks/E1-core-match/E1.1-dispatch-registry/c-test-registry/TASK.md) | ✅ | 60m | E1.1.b |  |
| E1.2 | &nbsp;&nbsp;&nbsp;&nbsp;**[Remaining player movement handlers (06:803F table)](tasks/E1-core-match/E1.2-player-movements/GROUP.md)** | ✅ |  | E1.1 |  |
| E1.2.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $00/$13/$17/$18/$1E/$1F/$2C (80F9), $14 (812E), $1A (817F)](tasks/E1-core-match/E1.2-player-movements/a-80F9-812E-817F/TASK.md) | ✅ | 60m |  |  |
| E1.2.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $06 (8225) and $1D (8437)](tasks/E1-core-match/E1.2-player-movements/b-8225-8437/TASK.md) | ✅ | 45m |  |  |
| E1.2.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $24 (8571) and $2F (85DE)](tasks/E1-core-match/E1.2-player-movements/c-8571-85DE/TASK.md) | ✅ | 60m |  |  |
| E1.2.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $27 (862B) and $2A (8651)](tasks/E1-core-match/E1.2-player-movements/d-862B-8651/TASK.md) | ✅ | 45m |  |  |
| E1.2.e | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $2B (869A) and $25 (86AA)](tasks/E1-core-match/E1.2-player-movements/e-869A-86AA/TASK.md) | ✅ | 45m |  |  |
| E1.2.f | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $56 (879F), $57 (87DF), $55 (884E)](tasks/E1-core-match/E1.2-player-movements/f-879F-87DF-884E/TASK.md) | ✅ | 60m |  |  |
| E1.2.g | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $49/$4B/$4D/$4F (896C)](tasks/E1-core-match/E1.2-player-movements/g-896C/TASK.md) | ✅ | 45m |  |  |
| E1.2.h | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $43 (8B27), $47 (8B37), $44 (8B59)](tasks/E1-core-match/E1.2-player-movements/h-8B27-8B37-8B59/TASK.md) | ✅ | 45m |  |  |
| E1.2.i | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Invalid table entries $5D/$5E/$5F](tasks/E1-core-match/E1.2-player-movements/i-invalid-entries/TASK.md) | ✅ | 30m |  |  |
| E1.2.j | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Movements $0E (837D), $3D (8835), $59 (87FC) on already ported addresses](tasks/E1-core-match/E1.2-player-movements/j-shared-addresses/TASK.md) | ✅ | 20m |  |  |
| E1.3 | &nbsp;&nbsp;&nbsp;&nbsp;**[Remaining ball movement handlers (06:8CAF table)](tasks/E1-core-match/E1.3-ball-movements/GROUP.md)** | ✅ |  | E1.1 |  |
| E1.3.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball $00 (8CE1) and $16 (8CE2)](tasks/E1-core-match/E1.3-ball-movements/a-8CE1-8CE2/TASK.md) | ✅ | 45m |  |  |
| E1.3.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball $0F (8D39) and $18 (903B)](tasks/E1-core-match/E1.3-ball-movements/b-8D39-903B/TASK.md) | ✅ | 30m |  |  |
| E1.3.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball $11 (8E21) and $12 (8E50)](tasks/E1-core-match/E1.3-ball-movements/c-8E21-8E50/TASK.md) | ✅ | 45m |  |  |
| E1.3.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball $0E (9226) and $0A (924C)](tasks/E1-core-match/E1.3-ball-movements/d-9226-924C/TASK.md) | ✅ | 45m |  |  |
| E1.3.e | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball $17 (926B) and $0B (929F)](tasks/E1-core-match/E1.3-ball-movements/e-926B-929F/TASK.md) | ✅ | 45m |  |  |
| E1.3.f | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball $10 (92D4) and $0D (93D1)](tasks/E1-core-match/E1.3-ball-movements/f-92D4-93D1/TASK.md) | ✅ | 45m |  |  |
| E1.3.g | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Ball table entry $19 (BD60)](tasks/E1-core-match/E1.3-ball-movements/g-invalid-entry/TASK.md) | ✅ | 20m |  |  |
| E1.4 | &nbsp;&nbsp;&nbsp;&nbsp;**[Remaining AI orders and carrier targets](tasks/E1-core-match/E1.4-ai-orders/GROUP.md)** | ✅ |  |  |  |
| E1.4.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Survey unported AI orders and split into tasks](tasks/E1-core-match/E1.4-ai-orders/a-survey/TASK.md) | ✅ | 60m |  |  |
| E1.5 | &nbsp;&nbsp;&nbsp;&nbsp;**[Headless full-match runs (integration check)](tasks/E1-core-match/E1.5-full-match-runs/GROUP.md)** | ✅ |  |  |  |
| E1.5.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Multi-seed headless run harness](tasks/E1-core-match/E1.5-full-match-runs/a-multi-seed-runner/TASK.md) | ✅ | 45m |  |  |
| E1.5.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Acceptance: 20 seeds reach the results screen](tasks/E1-core-match/E1.5-full-match-runs/b-acceptance/TASK.md) | ✅ | 60m | E1.2, E1.3, E1.4, E1.5.a, E1.7 |  |
| E1.6 | &nbsp;&nbsp;&nbsp;&nbsp;**[Results screen (screen 3, far $2F = 02:BB5D)](tasks/E1-core-match/E1.6-results-screen/GROUP.md)** | ✅ |  |  |  |
| E1.6.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Survey far $2F and split into tasks](tasks/E1-core-match/E1.6-results-screen/a-survey/TASK.md) | ✅ | 60m |  |  |
| E1.6.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Decide how Core gets the sound driver flag $07E5 (results screen)](tasks/E1-core-match/E1.6-results-screen/b-decision/TASK.md) | ✅ | 15m | E1.6.a |  |
| E1.6.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Port the results screen far $2F = 02:BB5D (split by sub-screen if needed)](tasks/E1-core-match/E1.6-results-screen/c-port/TASK.md) | ✅ | 60m | E1.8 |  |
| E1.7 | &nbsp;&nbsp;&nbsp;&nbsp;**[Half-time sub-menus and the $57 bit-6 variant](tasks/E1-core-match/E1.7-halftime-submenus/GROUP.md)** | ✅ |  |  |  |
| E1.7.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Survey half-time sub-menus and split into tasks](tasks/E1-core-match/E1.7-halftime-submenus/a-survey/TASK.md) | ✅ | 60m |  |  |
| E1.7.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 7 (05:97F5) and EFAD](tasks/E1-core-match/E1.7-halftime-submenus/b-menu-7/TASK.md) | ✅ | 60m |  |  |
| E1.7.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 8 (05:A0E0)](tasks/E1-core-match/E1.7-halftime-submenus/c-menu-8/TASK.md) | ✅ | 60m | E1.7.b |  |
| E1.7.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 9 (05:8893)](tasks/E1-core-match/E1.7-halftime-submenus/d-menu-9/TASK.md) | ✅ | 60m | E1.7.b |  |
| E1.7.e | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen $0A (05:A281)](tasks/E1-core-match/E1.7-halftime-submenus/e-menu-0A/TASK.md) | ✅ | 60m | E1.7.b |  |
| E1.7.f | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen $0B (05:A576)](tasks/E1-core-match/E1.7-halftime-submenus/f-menu-0B/TASK.md) | ✅ | 60m | E1.7.b |  |
| E1.7.g | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen $0F (05:B47C)](tasks/E1-core-match/E1.7-halftime-submenus/g-menu-0F/TASK.md) | ✅ | 60m | E1.7.b |  |
| E1.7.h | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen $0D (05:A778)](tasks/E1-core-match/E1.7-halftime-submenus/h-menu-0D/TASK.md) | ✅ | 60m | E1.7.b |  |
| E1.7.i | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Half-time menu in the $57 bit-6 mode (screen $13, 05:92CD)](tasks/E1-core-match/E1.7-halftime-submenus/i-bit6-mode/TASK.md) | ✅ | 60m | E1.7.b |  |
| E1.7.j | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Mesen capture of each half-time sub-menu](tasks/E1-core-match/E1.7-halftime-submenus/j-capture/TASK.md) | ✅ | 45m | E1.7.b |  |
| E1.8 | &nbsp;&nbsp;&nbsp;&nbsp;**[Sound driver in Core (bank 00, NMI 07:C308)](tasks/E1-core-match/E1.8-sound-driver/GROUP.md)** | ✅ |  |  |  |
| E1.8.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Port 00:8006 (requests) and 00:8183 (frame update) with APU output](tasks/E1-core-match/E1.8-sound-driver/a-port/TASK.md) | ✅ | 60m |  |  |
| E1.8.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Run the driver once per NMI in the match loop; verify $07xx against recordings](tasks/E1-core-match/E1.8-sound-driver/b-integration/TASK.md) | ✅ | 60m | E1.8.a |  |
| E1.9 | &nbsp;&nbsp;&nbsp;&nbsp;**[NMI weather routines are simulation state](tasks/E1-core-match/E1.9-nmi-weather/GROUP.md)** | ✅ |  |  |  |
| E1.9.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Core runs the full NMI's weather routines](tasks/E1-core-match/E1.9-nmi-weather/a-weather-in-core/TASK.md) | ✅ | 60m | E4.3.n, E4.3.x | → claude |
| E10 | **[Weak PCs, release builds and installer](tasks/E10-release/GROUP.md)** | ✅ |  |  |  |
| E10.a | &nbsp;&nbsp;&nbsp;&nbsp;[Performance budget, reference machine and release plan](tasks/E10-release/a-budget/TASK.md) | ⏸ | 45m |  |  |
| E10.b | &nbsp;&nbsp;&nbsp;&nbsp;[Release archive: game, team editor, server, packs and instructions in one zip; build guide](tasks/E10-release/b-release-archive/TASK.md) | ✅ | 45m |  | → claude |
| E10.c | &nbsp;&nbsp;&nbsp;&nbsp;[GitHub release: tag, changelog and the release zip attached (scripts/Publish-Release.ps1, CHANGELOG.md)](tasks/E10-release/c-github-release/TASK.md) | ✅ | 45m | E10.b | → claude |
| E10.d | &nbsp;&nbsp;&nbsp;&nbsp;[Build v0.4.0 with the match referee, OBS tools and Mednafen guides](tasks/E10-release/d-release-040/TASK.md) | ✅ | 30m | E10.c, E32.j, E33.a, E34.b | → codex |
| E10.e | &nbsp;&nbsp;&nbsp;&nbsp;[Release v0.5.0 with the phase editor, skill interactions and Mednafen host migration](tasks/E10-release/e-release-050/TASK.md) | ✅ | 40m | E10.d, E34.c, E35.c | → codex |
| E10.f | &nbsp;&nbsp;&nbsp;&nbsp;[Release v0.5.1 with the drawing tools, layers and player body editor](tasks/E10-release/f-release-051/TASK.md) | ✅ | 30m | E10.e, E27.t | → codex |
| E10.g | &nbsp;&nbsp;&nbsp;&nbsp;[Update the GitHub README for the native Windows client and current releases](tasks/E10-release/g-github-readme/TASK.md) | ✅ | 15m | E10.f | → codex |
| E10.h | &nbsp;&nbsp;&nbsp;&nbsp;[Release v0.5.2 with reception, knee and online input changes](tasks/E10-release/h-release-052/TASK.md) | ✅ | 30m | E10.g, E32.n | → codex |
| E10.i | &nbsp;&nbsp;&nbsp;&nbsp;[Prepare a Russian Emu-Land post and illustrated player guide](tasks/E10-release/i-emu-land/TASK.md) | ✅ | 30m | E10.h | → codex |
| E10.j | &nbsp;&nbsp;&nbsp;&nbsp;[Localize the Emu-Land post and illustrated player guide into English](tasks/E10-release/j-emu-land-en/TASK.md) | ✅ | 20m | E10.i | → codex |
| E10.k | &nbsp;&nbsp;&nbsp;&nbsp;[Build v0.5.3 with the latest screen, transition and startup changes](tasks/E10-release/k-release-053/TASK.md) | ✅ | 30m | E10.j, E22.t | → codex |
| E10.l | &nbsp;&nbsp;&nbsp;&nbsp;[Prepare the local v0.6.0 release](tasks/E10-release/l-release-060/TASK.md) | ✅ | 30m | E10.k, E33.f, E36.c, E37.g | → codex |
| E10.m | &nbsp;&nbsp;&nbsp;&nbsp;[Prepare v0.7.1 for publication with network career and stadium editing](tasks/E10-release/m-release-071/TASK.md) | ✅ | 30m | E10.l, E36.g, E25.ag, E33.i, E41.n | → codex |
| E11 | **[Modern view: 16:9 widescreen, no sprite flicker or limits](tasks/E11-modern-view/GROUP.md)** | ✅ |  |  |  |
| E11.a | &nbsp;&nbsp;&nbsp;&nbsp;[Research: field background streaming, OAM builder, camera limits](tasks/E11-modern-view/a-research/TASK.md) | ✅ | 60m | E4.12 | → claude |
| E11.b | &nbsp;&nbsp;&nbsp;&nbsp;[Whole-field background layer for any view width](tasks/E11-modern-view/b-wide-background/TASK.md) | ✅ | 60m | E11.g | → claude |
| E11.c | &nbsp;&nbsp;&nbsp;&nbsp;[All objects drawn every frame: no OAM limit, no rotation, no 8-per-line limit](tasks/E11-modern-view/c-all-sprites/TASK.md) | ✅ | 60m | E11.g | → claude |
| E11.d | &nbsp;&nbsp;&nbsp;&nbsp;[Widescreen view: 16:9 canvas, field on top, HUD area at the bottom](tasks/E11-modern-view/d-widescreen-view/TASK.md) | ✅ | 60m | E11.b, E11.c, E11.h | → claude |
| E11.e | &nbsp;&nbsp;&nbsp;&nbsp;[Client: aspect setting (4:3 classic / 16:9) and the modern view on screen](tasks/E11-modern-view/e-client-toggle/TASK.md) | ✅ | 60m | E11.d | → claude |
| E11.f | &nbsp;&nbsp;&nbsp;&nbsp;[No frame drops: frame-time budget under the heaviest scenes](tasks/E11-modern-view/f-performance/TASK.md) | ✅ | 60m | E11.e | → claude |
| E11.g | &nbsp;&nbsp;&nbsp;&nbsp;[Wide visibility rule in Core: objects in the 16:9 view count as visible](tasks/E11-modern-view/g-wide-visibility/TASK.md) | ✅ | 60m | E11.a | → claude |
| E11.h | &nbsp;&nbsp;&nbsp;&nbsp;[Wide weather: rain, snow and lightning over the whole 16:9 view](tasks/E11-modern-view/h-wide-weather/TASK.md) | ✅ | 60m | E11.g | → claude |
| E12 | **[T358 ROM hack as the reference for the new modes](tasks/E12-t358-research/GROUP.md)** | ✅ |  |  |  |
| E12.a | &nbsp;&nbsp;&nbsp;&nbsp;[T358 ROM: real mapper, bank layout, relation to Goal 3 and the Japanese original](tasks/E12-t358-research/a-rom-format/TASK.md) | ✅ | 60m |  | → claude |
| E12.b | &nbsp;&nbsp;&nbsp;&nbsp;[T358 screens and settings: RAM of the menus and how they set up a match](tasks/E12-t358-research/b-screens-ram/TASK.md) | ✅ | 60m | E12.a | → claude |
| E12.c | &nbsp;&nbsp;&nbsp;&nbsp;[T358 penalty shootout: rules, kicker order, sudden death, PK modes](tasks/E12-t358-research/c-penalties/TASK.md) | ✅ | 60m | E12.b | → claude |
| E12.d | &nbsp;&nbsp;&nbsp;&nbsp;[T358 overtime, pause owner and countdown, HUD data (minimap, weather meters)](tasks/E12-t358-research/d-overtime-pause-hud/TASK.md) | ✅ | 60m | E12.b | → claude |
| E12.e | &nbsp;&nbsp;&nbsp;&nbsp;[T358 line-up screen: formations, captain, substitutions, player stats shown](tasks/E12-t358-research/e-lineup-stats/TASK.md) | ✅ | 60m | E12.b | → claude |
| E12.f | &nbsp;&nbsp;&nbsp;&nbsp;[T358 sprites: team sheets (all player frames) and super shot sheets as PNG](tasks/E12-t358-research/f-sprites/TASK.md) | ✅ | 60m | E12.a | → claude |
| E13 | **[New game flow: match setup, series, overtime, penalties, pause](tasks/E13-game-flow/GROUP.md)** | ✅ |  |  |  |
| E13.a | &nbsp;&nbsp;&nbsp;&nbsp;[MatchConfig: the settings of a match, serializable](tasks/E13-game-flow/a-match-config/TASK.md) | ✅ | 60m | E12.b | → claude |
| E13.b | &nbsp;&nbsp;&nbsp;&nbsp;[Start a match from MatchConfig without the original menus](tasks/E13-game-flow/b-start-from-config/TASK.md) | ✅ | 60m | E13.a | → claude |
| E13.c | &nbsp;&nbsp;&nbsp;&nbsp;[Series and autoban: team pool, used teams, series score](tasks/E13-game-flow/c-series-autoban/TASK.md) | ✅ | 60m | E13.a | → claude |
| E13.d | &nbsp;&nbsp;&nbsp;&nbsp;[Overtime: two extra halves when the score is level](tasks/E13-game-flow/d-overtime/TASK.md) | ✅ | 60m | E13.b, E12.d | → claude |
| E13.e | &nbsp;&nbsp;&nbsp;&nbsp;[Penalty shootout and the two PK modes](tasks/E13-game-flow/e-penalties/TASK.md) | ✅ | 60m | E13.d, E12.c | → claude |
| E13.f | &nbsp;&nbsp;&nbsp;&nbsp;[Pause: who paused, countdown after resume](tasks/E13-game-flow/f-pause/TASK.md) | ✅ | 60m | E13.b, E12.d | → claude |
| E13.g | &nbsp;&nbsp;&nbsp;&nbsp;[Japan 1 and Japan 2: split the 12-player Japanese team into two teams of 6](tasks/E13-game-flow/g-japan-split/TASK.md) | ✅ | 60m | E13.c | → claude |
| E13.h | &nbsp;&nbsp;&nbsp;&nbsp;[Played teams are marked per side](tasks/E13-game-flow/h-used-per-side/TASK.md) | ✅ | 30m | E13.c | → claude |
| E13.i | &nbsp;&nbsp;&nbsp;&nbsp;[Penalties: only humans kick for a team with humans, a human keeps goal against the CPU](tasks/E13-game-flow/i-penalties-humans-only/TASK.md) | ✅ | 60m | E13.e, E6.f | → claude |
| E14 | **[New interface: menus, team select, settings, weather, match HUD](tasks/E14-new-ui/GROUP.md)** | ✅ |  |  |  |
| E14.a | &nbsp;&nbsp;&nbsp;&nbsp;[UI kit: pixel text (RU/EN), option rows, pad navigation, NES-style screens](tasks/E14-new-ui/a-ui-kit/TASK.md) | ✅ | 60m | E15.a | → claude |
| E14.b | &nbsp;&nbsp;&nbsp;&nbsp;[Main menu: players per team, CPU, modes, overtime/penalties, SELECT switch, host](tasks/E14-new-ui/b-main-menu/TASK.md) | ✅ | 60m | E14.a, E13.a | → claude |
| E14.c | &nbsp;&nbsp;&nbsp;&nbsp;[Team select: autoban, two scrolling lists, series score, used teams](tasks/E14-new-ui/c-team-select/TASK.md) | ✅ | 60m | E14.b, E13.c | → claude |
| E14.d | &nbsp;&nbsp;&nbsp;&nbsp;[Match settings screen: half time, bot speed, start humidity](tasks/E14-new-ui/d-match-settings/TASK.md) | ✅ | 60m | E14.c | → claude |
| E14.e | &nbsp;&nbsp;&nbsp;&nbsp;[Weather screen: rain, wind, ground, lightning, tornado](tasks/E14-new-ui/e-weather/TASK.md) | ✅ | 60m | E14.d | → claude |
| E14.f | &nbsp;&nbsp;&nbsp;&nbsp;[Match HUD: time, half, scores, minimap, wind and weather meters, pause owner](tasks/E14-new-ui/f-match-hud/TASK.md) | ✅ | 60m | E11.f, E13.f, E12.d | → claude |
| E14.g | &nbsp;&nbsp;&nbsp;&nbsp;[Replace the original menus in the client; keep them in Core for tests](tasks/E14-new-ui/g-replace-classic/TASK.md) | ✅ | 60m | E14.e, E14.f, E14.h, E13.e | → claude |
| E14.h | &nbsp;&nbsp;&nbsp;&nbsp;[Line-up screen: formation, captain, substitutions with player stats](tasks/E14-new-ui/h-lineup-screen/TASK.md) | ✅ | 60m | E14.c, E12.e, E13.g | → claude |
| E14.h.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Locker room menu before the half (T358 02/84) and its captain flow](tasks/E14-new-ui/h-lineup-screen/1-locker-room/TASK.md) | ✅ | 60m | E14.m | → claude |
| E14.h.2 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Tactics screen (T358 02/87): formation and substitutions with player cards](tasks/E14-new-ui/h-lineup-screen/2-tactics/TASK.md) | ✅ | 60m | E14.h.1, E14.h.3 | → claude |
| E14.h.3 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Player names in Russian and English](tasks/E14-new-ui/h-lineup-screen/3-player-names/TASK.md) | ✅ | 30m |  | → claude |
| E14.h.4 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Locker room "Погода" (T358 02/88, original 02/08 weather forecast)](tasks/E14-new-ui/h-lineup-screen/4-weather-forecast/TASK.md) | ✅ | 60m | E14.h.1, E14.n | → claude |
| E14.h.5 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Locker room "Музыка" (T358 02/8B): the team's music](tasks/E14-new-ui/h-lineup-screen/5-music/TASK.md) | ✅ | 60m | E14.h.1 | → claude |
| E14.i | &nbsp;&nbsp;&nbsp;&nbsp;[Developer review fixes: minimap readability, A moves on, no double Start](tasks/E14-new-ui/i-review-fixes/TASK.md) | ✅ | 45m | E14.e, E14.f | → claude |
| E14.j | &nbsp;&nbsp;&nbsp;&nbsp;[Developer review fixes 2: sprites stay in the pause, minimap number without a box](tasks/E14-new-ui/j-review-fixes-2/TASK.md) | ✅ | 30m | E14.i | → claude |
| E14.k | &nbsp;&nbsp;&nbsp;&nbsp;[Developer review fixes 3: number-only marks, minimap markings on every surface, penalty junction](tasks/E14-new-ui/k-review-fixes-3/TASK.md) | ✅ | 45m | E14.j | → claude |
| E14.l | &nbsp;&nbsp;&nbsp;&nbsp;[Developer review fixes 4: bot dots outlined, B goes back a setting, penalty junction by CHR bank](tasks/E14-new-ui/l-review-fixes-4/TASK.md) | ✅ | 45m | E14.k | → claude |
| E14.m | &nbsp;&nbsp;&nbsp;&nbsp;[The original's versus animation between the weather and the half settings](tasks/E14-new-ui/m-versus-screen/TASK.md) | ✅ | 60m | E14.l | → claude |
| E14.n | &nbsp;&nbsp;&nbsp;&nbsp;[Half settings before every half: the new screen instead of the original's locker room](tasks/E14-new-ui/n-half-time-flow/TASK.md) | ✅ | 60m | E14.h, E14.m | → claude |
| E14.o | &nbsp;&nbsp;&nbsp;&nbsp;[Menu music as in the original; the chosen tune plays in the menus](tasks/E14-new-ui/o-menu-music/TASK.md) | ✅ | 60m | E14.h.5 | → claude |
| E14.q | &nbsp;&nbsp;&nbsp;&nbsp;[Team emblems (and names on the versus screen) as T358 draws them](tasks/E14-new-ui/q-t358-emblems/TASK.md) | ✅ | 60m | E14.m | → claude |
| E14.r | &nbsp;&nbsp;&nbsp;&nbsp;[Tactics as in T358: characters assigned to field positions, faces, then bot behaviour](tasks/E14-new-ui/r-tactics-t358/TASK.md) | ✅ | 60m | E14.h.2 | → claude |
| E15 | **[Russian and English](tasks/E15-localization/GROUP.md)** | ✅ |  |  |  |
| E15.a | &nbsp;&nbsp;&nbsp;&nbsp;[String tables and the language setting](tasks/E15-localization/a-strings/TASK.md) | ✅ | 60m | E12.a, E11.e | → claude |
| E15.b | &nbsp;&nbsp;&nbsp;&nbsp;[Pixel font with Latin and Cyrillic](tasks/E15-localization/b-font/TASK.md) | ✅ | 60m | E15.a | → claude |
| E15.c | &nbsp;&nbsp;&nbsp;&nbsp;[Translate all texts: menus, teams, match messages, results](tasks/E15-localization/c-translate/TASK.md) | ✅ | 60m | E15.b, E14.g | → claude |
| E16 | **[Player colours: 7-8 colours per kit, foundation for customization](tasks/E16-player-palettes/GROUP.md)** | ✅ |  |  |  |
| E16.a | &nbsp;&nbsp;&nbsp;&nbsp;[Kit colour model and per-object RGB palettes in the modern view](tasks/E16-player-palettes/a-kit-model/TASK.md) | ✅ | 60m | E11.c | → claude |
| E16.b | &nbsp;&nbsp;&nbsp;&nbsp;[Sprite art with more than 3 colours: format and renderer support](tasks/E16-player-palettes/b-art-format/TASK.md) | ✅ | 60m | E16.a, E15.b, E14.f | → claude |
| E16.c | &nbsp;&nbsp;&nbsp;&nbsp;[Players in the match drawn with T358's graphics (heads per character, bodies, colours)](tasks/E16-player-palettes/c-t358-players/TASK.md) | ✅ | 120m | E12.f | → claude |
| E16.d | &nbsp;&nbsp;&nbsp;&nbsp;[T358 players: no crash on the score screen after a goal](tasks/E16-player-palettes/d-goal-crash/TASK.md) | ✅ | 30m | E16.c | → claude |
| E17 | **[Controls of the new modes: passes (T358's since E17.c)](tasks/E17-controls/GROUP.md)** | ✅ |  |  |  |
| E17.a | &nbsp;&nbsp;&nbsp;&nbsp;[Passes by press length: short to a teammate in the direction, lofted, strong; curl](tasks/E17-controls/a-pass-by-hold/TASK.md) | ✅ | 60m | E13.d | → claude |
| E17.b | &nbsp;&nbsp;&nbsp;&nbsp;[How T358 passes (every pass but the kickoff's)](tasks/E17-controls/b-t358-passes/TASK.md) | ✅ | 60m | E17.a | → claude |
| E17.c | &nbsp;&nbsp;&nbsp;&nbsp;[The T358 passes in the new modes (replaces E17.a's hold rule)](tasks/E17-controls/c-t358-passes-port/TASK.md) | ✅ | 120m | E17.b | → claude |
| E18 | **[Non-game screens look like T358 (layout, sprites, backgrounds)](tasks/E18-t358-screens/GROUP.md)** | ✅ |  |  |  |
| E18.a | &nbsp;&nbsp;&nbsp;&nbsp;[T358 reference captures of every non-game screen (PNG + objects + palettes)](tasks/E18-t358-screens/a-t358-captures/TASK.md) | ✅ | 60m |  | → claude |
| E18.b | &nbsp;&nbsp;&nbsp;&nbsp;[Client screenshots of every non-game screen (smoke switch)](tasks/E18-t358-screens/b-client-captures/TASK.md) | ✅ | 60m |  | → claude |
| E18.c | &nbsp;&nbsp;&nbsp;&nbsp;[Survey: compare client screens with T358 and split into one leaf per screen](tasks/E18-t358-screens/c-survey/TASK.md) | ✅ | 60m | E18.a, E18.b | → claude |
| E18.d | &nbsp;&nbsp;&nbsp;&nbsp;[Pack: the hack's menu objects of types 5 and 7 (markers, coach, captain, cheerleader)](tasks/E18-t358-screens/d-menu-sprites/TASK.md) | ✅ | 60m | E18.c | → claude |
| E18.e | &nbsp;&nbsp;&nbsp;&nbsp;[Pack: the hack's type-6 flags, VS logo and ship, type-9 monk](tasks/E18-t358-screens/e-presentation-sprites/TASK.md) | ✅ | 60m | E18.d | → claude |
| E18.f | &nbsp;&nbsp;&nbsp;&nbsp;[Common look of the menus: T358 background, sprite layer, marker cursor](tasks/E18-t358-screens/f-common-look/TASK.md) | ✅ | 60m | E18.d | → claude |
| E18.g | &nbsp;&nbsp;&nbsp;&nbsp;[Main menu as T358 02/81](tasks/E18-t358-screens/g-main-menu/TASK.md) | ✅ | 60m | E18.f | → claude |
| E18.h | &nbsp;&nbsp;&nbsp;&nbsp;[Team select as T358 02/85](tasks/E18-t358-screens/h-team-select/TASK.md) | ✅ | 60m | E18.f | → claude |
| E18.i | &nbsp;&nbsp;&nbsp;&nbsp;[Match settings and weather as T358 02/86](tasks/E18-t358-screens/i-settings-weather/TASK.md) | ✅ | 60m | E18.f | → claude |
| E18.j | &nbsp;&nbsp;&nbsp;&nbsp;[Locker room as T358 02/84](tasks/E18-t358-screens/j-locker-room/TASK.md) | ✅ | 60m | E18.f | → claude |
| E18.k | &nbsp;&nbsp;&nbsp;&nbsp;[Information screen (T358 02/89)](tasks/E18-t358-screens/k-information/TASK.md) | ✅ | 60m | E18.j | → claude |
| E18.l | &nbsp;&nbsp;&nbsp;&nbsp;[Tactics as T358 02/87 (faces on the board, substitutes box)](tasks/E18-t358-screens/l-tactics/TASK.md) | ✅ | 60m | E18.f | → claude |
| E18.m | &nbsp;&nbsp;&nbsp;&nbsp;[Weather forecast as T358 02/88](tasks/E18-t358-screens/m-forecast/TASK.md) | ✅ | 60m | E18.f | → claude |
| E18.n | &nbsp;&nbsp;&nbsp;&nbsp;[Music as T358 02/8B](tasks/E18-t358-screens/n-music/TASK.md) | ✅ | 60m | E18.f | → claude |
| E18.o | &nbsp;&nbsp;&nbsp;&nbsp;[Presentation screen as T358 02/83](tasks/E18-t358-screens/o-presentation/TASK.md) | ✅ | 60m | E18.e, E18.f | → claude |
| E18.p | &nbsp;&nbsp;&nbsp;&nbsp;[Title screen as T358 01/0A](tasks/E18-t358-screens/p-title/TASK.md) | ✅ | 60m | E18.e, E18.f, E18.k | → claude |
| E18.q | &nbsp;&nbsp;&nbsp;&nbsp;[Intro screens as T358 01/01 and 01/03](tasks/E18-t358-screens/q-intro/TASK.md) | ✅ | 60m | E18.p | → claude |
| E18.r | &nbsp;&nbsp;&nbsp;&nbsp;[Halftime scoreboard and tie screen texts as T358 00/08, 00/0C](tasks/E18-t358-screens/r-halftime/TASK.md) | ✅ | 60m | E18.o, E18.k | → claude |
| E19 | **[Fill view: the field fills the client window (third screen setting)](tasks/E19-fill-view/GROUP.md)** | ✅ |  | E18 |  |
| E19.a | &nbsp;&nbsp;&nbsp;&nbsp;[Design: fill view sizes, cap and frame, and its relation to the match's view rule](tasks/E19-fill-view/a-design/TASK.md) | ✅ | 60m |  | → claude |
| E19.b | &nbsp;&nbsp;&nbsp;&nbsp;[Core: the Fill view rule (640 x 256 area), visibility, markers and snapshot flag](tasks/E19-fill-view/b-core-fill-rule/TASK.md) | ✅ | 60m |  | → claude |
| E19.c | &nbsp;&nbsp;&nbsp;&nbsp;[Core: match config version 2 with a view-rule byte (Classic, Wide, Fill)](tasks/E19-fill-view/c-config-fill/TASK.md) | ✅ | 60m | E19.b | → claude |
| E19.d | &nbsp;&nbsp;&nbsp;&nbsp;[Presentation: field view and sprites of the rule area at any size (Fill 640 x 256)](tasks/E19-fill-view/d-presentation-fill-view/TASK.md) | ✅ | 60m | E19.b | → claude |
| E19.e | &nbsp;&nbsp;&nbsp;&nbsp;[Presentation: weather over the whole Fill area](tasks/E19-fill-view/e-fill-weather/TASK.md) | ✅ | 60m | E19.d | → claude |
| E19.f | &nbsp;&nbsp;&nbsp;&nbsp;[Presentation: fill canvas composition (drawn area, HUD band, frame mask, pillarbox)](tasks/E19-fill-view/f-fill-canvas/TASK.md) | ✅ | 60m | E19.d | → claude |
| E19.g | &nbsp;&nbsp;&nbsp;&nbsp;[Client: the fill screen setting, scale rule and a canvas that follows the window](tasks/E19-fill-view/g-client-fill-setting/TASK.md) | ✅ | 60m | E19.c, E19.f | → claude |
| E19.h | &nbsp;&nbsp;&nbsp;&nbsp;[Client: decorative frame around the fill canvas (placeholder until the art is given)](tasks/E19-fill-view/h-decorative-frame/TASK.md) | ✅ | 60m | E19.g | → claude |
| E19.i | &nbsp;&nbsp;&nbsp;&nbsp;[Frame-time check of the fill views, as E11.f](tasks/E19-fill-view/i-fill-performance/TASK.md) | ✅ | 60m | E19.e, E19.g | → claude |
| E19.j | &nbsp;&nbsp;&nbsp;&nbsp;[Client: the fill view's decorative frame made of the characters' sprites](tasks/E19-fill-view/j-sprite-frame/TASK.md) | ✅ | 60m | E19.h | → claude |
| E2 | **[Coverage of game modes, options and determinism](tasks/E2-coverage/GROUP.md)** | ✅ |  |  |  |
| E2.1 | &nbsp;&nbsp;&nbsp;&nbsp;**[Mode and option captures](tasks/E2-coverage/E2.1-mode-captures/GROUP.md)** | ✅ |  |  |  |
| E2.1.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Capture plan for modes, weather and teams](tasks/E2-coverage/E2.1-mode-captures/a-plan/TASK.md) | ✅ | 45m | E3.1.b |  |
| E2.1.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Replay the new captures in the event test](tasks/E2-coverage/E2.1-mode-captures/b-replay/TASK.md) | ✅ | 45m | E2.1.a |  |
| E2.2 | &nbsp;&nbsp;&nbsp;&nbsp;[Survey demo mode (07:C4DB)](tasks/E2-coverage/E2.2-demo-mode/TASK.md) | ✅ | 45m |  |  |
| E2.3 | &nbsp;&nbsp;&nbsp;&nbsp;[Determinism and speed of headless steps](tasks/E2-coverage/E2.3-determinism-performance/TASK.md) | ✅ | 45m | E1.5.a |  |
| E2.3.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Remove captured animation callbacks from Step](tasks/E2-coverage/E2.3-determinism-performance/a-allocation-callbacks/TASK.md) | ✅ | 60m |  |  |
| E2.3.2 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Full-match determinism and allocation acceptance](tasks/E2-coverage/E2.3-determinism-performance/b-full-match-acceptance/TASK.md) | ✅ | 60m | E1.5.b, E2.3.1 |  |
| E20 | **[Kit colours chosen for a match and seen by every player](tasks/E20-kit-colours/GROUP.md)** | ✅ |  | E16 |  |
| E20.a | &nbsp;&nbsp;&nbsp;&nbsp;[Design: a match's kits shared with every client (option b), chosen from pack and mod kit files](tasks/E20-kit-colours/a-design/TASK.md) | ✅ | 60m | E5.e |  |
| E20.b | &nbsp;&nbsp;&nbsp;&nbsp;[Content: named kit variants per team in kit files](tasks/E20-kit-colours/b-kit-names/TASK.md) | ✅ | 60m | E20.a | → claude |
| E20.c | &nbsp;&nbsp;&nbsp;&nbsp;[Presentation: match kits per side (wire form), side kits in SpritePalettes, clash rule](tasks/E20-kit-colours/c-match-kits/TASK.md) | ✅ | 60m | E20.a | → claude |
| E20.d | &nbsp;&nbsp;&nbsp;&nbsp;[Client: kit choice in the locker room before the match; the match draws the match kits](tasks/E20-kit-colours/d-client-kit-choice/TASK.md) | ✅ | 60m | E20.b, E20.c | → claude |
| E20.e | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay: match kits in LobbyState and Start, captain MenuEdit "kit"](tasks/E20-kit-colours/e-netplay-kits/TASK.md) | ✅ | 60m | E20.c, E5.c, E5.e | → claude |
| E20.f | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay kits in the client and the hosts: clash rule, captain's picker, Start.Kits drawn](tasks/E20-kit-colours/f-netplay-kit-client/TASK.md) | ✅ | 45m | E20.e, E20.d, E5.m, E5.l | → claude |
| E20.g | &nbsp;&nbsp;&nbsp;&nbsp;[A kit clash blocks the match start and tells the captain to change the kit](tasks/E20-kit-colours/g-clash-blocks-start/TASK.md) | ✅ | 60m | E20.j | → claude |
| E20.h | &nbsp;&nbsp;&nbsp;&nbsp;[Kit picks from T358's kit table, saved per team; random non-clashing kit for an AI side](tasks/E20-kit-colours/h-kit-pick-model/TASK.md) | ✅ | 60m | E20.f | → claude |
| E20.i | &nbsp;&nbsp;&nbsp;&nbsp;[Team select: after the team, choose the field player's and the keeper's kit (Left/Right shirt, Up/Down shorts)](tasks/E20-kit-colours/i-team-select-kits/TASK.md) | ✅ | 60m | E20.h | → claude |
| E20.j | &nbsp;&nbsp;&nbsp;&nbsp;[Locker room "Kit" menu: Shirt / Shorts items (field and keeper) changed with Left/Right, clash warning](tasks/E20-kit-colours/j-kit-menu-colours/TASK.md) | ✅ | 45m | E20.i | → claude |
| E20.k | &nbsp;&nbsp;&nbsp;&nbsp;["Netplay protocol and server: kit picks (T358 table), AI random non-clashing, clash refuses ready and Start"](tasks/E20-kit-colours/k-netplay-kit-picks/TASK.md) | ✅ | 90m | E20.g | → claude |
| E20.l | &nbsp;&nbsp;&nbsp;&nbsp;["Netplay team select on the game's team select screen, kits dressed as offline"](tasks/E20-kit-colours/l-netplay-team-select/TASK.md) | ✅ | 90m | E20.k | → claude |
| E20.m | &nbsp;&nbsp;&nbsp;&nbsp;["Netplay Tactics phase on the game's locker room with the Kit menu; В игру refused on a clash"](tasks/E20-kit-colours/m-netplay-locker-room/TASK.md) | ✅ | 60m | E20.l | → claude |
| E20.n | &nbsp;&nbsp;&nbsp;&nbsp;["Netplay smoke: two captains in clashing kits are refused, one changes, the match starts in the chosen kits"](tasks/E20-kit-colours/n-netplay-kit-smoke/TASK.md) | ✅ | 45m | E20.m | → claude |
| E21 | **[Agent workflow: fewer tool calls, context that survives a new session](tasks/E21-agent-workflow/GROUP.md)** | ✅ |  |  |  |
| E21.a | &nbsp;&nbsp;&nbsp;&nbsp;[scripts/task.py (start, test, finish, now, clean), tasks/NOW.md, docs/DECISIONS.md](tasks/E21-agent-workflow/a-task-script/TASK.md) | ✅ | 60m |  | → claude |
| E21.b | &nbsp;&nbsp;&nbsp;&nbsp;[task.py finish: NOW.md and the board go into the merge commit (no extra board commit)](tasks/E21-agent-workflow/b-board-in-merge/TASK.md) | ✅ | 15m | E21.a | → claude |
| E21.c | &nbsp;&nbsp;&nbsp;&nbsp;[task.py fixes: git warnings are not conflicts; failing tests show their messages](tasks/E21-agent-workflow/c-script-fixes/TASK.md) | ✅ | 20m | E21.b | → claude |
| E22 | **[Screen and menu polish after the developer's review (2026-12-09)](tasks/E22-screen-polish/GROUP.md)** | ✅ |  | E14, E18, E19 |  |
| E22.a | &nbsp;&nbsp;&nbsp;&nbsp;[Every full-screen picture fills the window: height scale, side bars in the background colour](tasks/E22-screen-polish/a-window-fill/TASK.md) | ✅ | 60m |  | → claude |
| E22.aa | &nbsp;&nbsp;&nbsp;&nbsp;[Use the Minibattle setup background across the client](tasks/E22-screen-polish/aa-background/TASK.md) | ✅ | 25m | E22.z | → codex |
| E22.ab | &nbsp;&nbsp;&nbsp;&nbsp;[Use pack artwork on career stadium screens and match previews](tasks/E22-screen-polish/ab-match-art/TASK.md) | ✅ | 40m | E33.g, E36.d | → codex |
| E22.ac | &nbsp;&nbsp;&nbsp;&nbsp;[Check goal coverage and match announcements in the HUD](tasks/E22-screen-polish/ac-match-banners/TASK.md) | ✅ | 55m | E22.ab, E33.g | → codex |
| E22.b | &nbsp;&nbsp;&nbsp;&nbsp;[T358 captures of the goal screen and the victory animation; survey and split](tasks/E22-screen-polish/b-goal-victory-survey/TASK.md) | ✅ | 60m | E22.e | → claude |
| E22.c | &nbsp;&nbsp;&nbsp;&nbsp;[Goal screen as T358 draws it](tasks/E22-screen-polish/c-goal-screen/TASK.md) | ✅ | 60m | E22.b | → claude |
| E22.d | &nbsp;&nbsp;&nbsp;&nbsp;[Victory animation as T358 draws it](tasks/E22-screen-polish/d-victory-screen/TASK.md) | ✅ | 60m | E22.c | → claude |
| E22.e | &nbsp;&nbsp;&nbsp;&nbsp;[Settings screen in the game's style (NES UI kit) with the animated cheerleader](tasks/E22-screen-polish/e-settings-screen/TASK.md) | ✅ | 60m | E22.h | → claude |
| E22.f | &nbsp;&nbsp;&nbsp;&nbsp;[Esc opens the settings anywhere: offline match pauses, netplay keeps running, leave-room item](tasks/E22-screen-polish/f-esc-settings/TASK.md) | ✅ | 45m | E22.e | → claude |
| E22.g | &nbsp;&nbsp;&nbsp;&nbsp;[Ctrl+R resets to the title screen (netplay: leave the room after a confirmation)](tasks/E22-screen-polish/g-ctrl-r-reset/TASK.md) | ✅ | 30m | E22.i | → claude |
| E22.h | &nbsp;&nbsp;&nbsp;&nbsp;[Menu sounds: move, choose and cancel as the original or T358 plays them](tasks/E22-screen-polish/h-menu-sounds/TASK.md) | ✅ | 60m | E22.g | → claude |
| E22.i | &nbsp;&nbsp;&nbsp;&nbsp;[Chosen menu items shown in red, as used teams; stats view of team select keeps the team](tasks/E22-screen-polish/i-chosen-red/TASK.md) | ✅ | 45m | E22.a, E20.g | → claude |
| E22.k | &nbsp;&nbsp;&nbsp;&nbsp;[Half time of 1 minute (choices 1, 2, 3, 4; default 2)](tasks/E22-screen-polish/k-one-minute-half/TASK.md) | ✅ | 45m | E22.i | → claude |
| E22.l | &nbsp;&nbsp;&nbsp;&nbsp;[Network game screens (Join, Lobby) in the game's style](tasks/E22-screen-polish/l-net-screens-style/TASK.md) | ✅ | 60m | E24.d | → claude |
| E22.m | &nbsp;&nbsp;&nbsp;&nbsp;[Boot screen and remaining dialogs in the game's style](tasks/E22-screen-polish/m-boot-style/TASK.md) | ✅ | 60m | E22.l | → claude |
| E22.n | &nbsp;&nbsp;&nbsp;&nbsp;[Network lobby screens fill the window](tasks/E22-screen-polish/n-lobby-fill/TASK.md) | ✅ | 20m | E22.l | → claude |
| E22.o | &nbsp;&nbsp;&nbsp;&nbsp;[Menu values in their old colours; a value the player picked is marked (dotted underline, pale tone)](tasks/E22-screen-polish/o-picked-mark/TASK.md) | ✅ | 30m | E22.e | → claude |
| E22.p | &nbsp;&nbsp;&nbsp;&nbsp;[Stadium screens: steady side bars, no victory figures](tasks/E22-screen-polish/p-stadium-steady/TASK.md) | ✅ | 30m | E22.d | → claude |
| E22.q | &nbsp;&nbsp;&nbsp;&nbsp;[Half time row fits the 256-px screen (five values)](tasks/E22-screen-polish/q-half-row-fit/TASK.md) | ✅ | 20m | E22.k | → claude |
| E22.r | &nbsp;&nbsp;&nbsp;&nbsp;[Adapt the modern HUD to 4:3, fit the window and animate scene gaps](tasks/E22-screen-polish/r-compact-hud/TASK.md) | ✅ | 60m | E22.q, E30.v | → codex |
| E22.s | &nbsp;&nbsp;&nbsp;&nbsp;[Measure cold launch and first match, document runtime requirements and stack](tasks/E22-screen-polish/s-startup-study/TASK.md) | ✅ | 55m | E22.r | → codex |
| E22.t | &nbsp;&nbsp;&nbsp;&nbsp;[Reduce boot work and first offline match hitches](tasks/E22-screen-polish/t-startup-optimization/TASK.md) | ✅ | 55m | E22.s | → codex |
| E22.u | &nbsp;&nbsp;&nbsp;&nbsp;[Simplify settings and explain scaling, pixels and tap buffering](tasks/E22-screen-polish/u-settings-review/TASK.md) | ✅ | 55m | E38.a | → codex |
| E22.v | &nbsp;&nbsp;&nbsp;&nbsp;[Show Misako beside the settings hints](tasks/E22-screen-polish/v-misako/TASK.md) | ✅ | 30m | E22.u | → codex |
| E22.w | &nbsp;&nbsp;&nbsp;&nbsp;[Three-item title screen with original football art](tasks/E22-screen-polish/w-title/TASK.md) | ✅ | 45m | E22.v | → codex |
| E22.x | &nbsp;&nbsp;&nbsp;&nbsp;[Use the chosen sunset artwork on the title screen](tasks/E22-screen-polish/x-sunset/TASK.md) | ✅ | 10m | E22.w | → codex |
| E22.y | &nbsp;&nbsp;&nbsp;&nbsp;[Five actions on the Game screen](tasks/E22-screen-polish/y-game-menu/TASK.md) | ✅ | 25m | E22.x | → codex |
| E22.z | &nbsp;&nbsp;&nbsp;&nbsp;[Show the intro once before the title and open Minibattle setup directly](tasks/E22-screen-polish/z-startup-intro/TASK.md) | ✅ | 20m | E22.y | → codex |
| E23 | **[Super shot rules: Original or Hack (T358), a game setting](tasks/E23-super-rules/GROUP.md)** | ✅ |  | E17, E13 |  |
| E23.a | &nbsp;&nbsp;&nbsp;&nbsp;[T358 super shots: finish the reading (no-super window, forced facing, new chains and scripts)](tasks/E23-super-rules/a-t358-supers-research/TASK.md) | ✅ | 90m |  | → claude |
| E23.b | &nbsp;&nbsp;&nbsp;&nbsp;[Core: ShotRule Original / Hack and the T358 super shots](tasks/E23-super-rules/b-core-shot-rule/TASK.md) | ✅ | 120m | E23.a | → claude |
| E23.c | &nbsp;&nbsp;&nbsp;&nbsp;[The "Super shots: Original / Hack" game setting, the host's value in netplay](tasks/E23-super-rules/c-setting-netplay/TASK.md) | ✅ | 60m | E23.b | → claude |
| E24 | **["Netplay lobby: captains draft the players into the teams' positions"](tasks/E24-lobby-draft/GROUP.md)** | ✅ |  | E5, E20 |  |
| E24.a | &nbsp;&nbsp;&nbsp;&nbsp;["Design: the captains' draft in the lobby (rules, messages, protocol 3)"](tasks/E24-lobby-draft/a-draft-design/TASK.md) | ✅ | 45m | E20.n | → claude |
| E24.b | &nbsp;&nbsp;&nbsp;&nbsp;["Game.Net: the lobby's draft rules and the protocol 3 messages"](tasks/E24-lobby-draft/b-draft-server/TASK.md) | ✅ | 60m | E24.a | → claude |
| E24.c | &nbsp;&nbsp;&nbsp;&nbsp;["Client: the draft screen (common list in the middle, two teams' positions, cursor, Ready, Reset)"](tasks/E24-lobby-draft/c-draft-screen/TASK.md) | ✅ | 60m | E24.b | → claude |
| E24.d | &nbsp;&nbsp;&nbsp;&nbsp;["Netplay smoke: captaincy handover, alternating picks, swap, return, reset by both, ready"](tasks/E24-lobby-draft/d-draft-smoke/TASK.md) | ✅ | 45m | E24.c | → claude |
| E25 | **[Fixes from the developer's review (2026-12-15)](tasks/E25-review-fixes/GROUP.md)** | ✅ |  | E22, E24 |  |
| E25.a | &nbsp;&nbsp;&nbsp;&nbsp;[Menu texts, visible room key, a confirmed default marked as picked](tasks/E25-review-fixes/a-menu-texts/TASK.md) | ✅ | 30m | E22.q | → claude |
| E25.aa | &nbsp;&nbsp;&nbsp;&nbsp;["Menu keys always work (Esc = B, F1 = settings), rebind by pressing the key on its row, reset controls by mouse"](tasks/E25-review-fixes/aa-menu-keys-esc/TASK.md) | ✅ | 90m | E25.x | → claude |
| E25.ab | &nbsp;&nbsp;&nbsp;&nbsp;["Locker room figures wear the match's chosen kit"](tasks/E25-review-fixes/ab-locker-kit/TASK.md) | ✅ | 30m | E25.aa | → claude |
| E25.ac | &nbsp;&nbsp;&nbsp;&nbsp;["The presentation's vehicle is drawn whole and enters from the window's right edge"](tasks/E25-review-fixes/ac-vehicle-whole/TASK.md) | ✅ | 30m | E25.ab | → claude |
| E25.ad | &nbsp;&nbsp;&nbsp;&nbsp;["The presentation's vehicle moves faster on a wider window (as far across it as on 4:3)"](tasks/E25-review-fixes/ad-vehicle-speed/TASK.md) | ✅ | 15m | E25.ac | → claude |
| E25.ae | &nbsp;&nbsp;&nbsp;&nbsp;["The presentation's ship gets a speed factor of its own, reaching the window's left edge"](tasks/E25-review-fixes/ae-ship-boost/TASK.md) | ✅ | 15m | E25.ad | → claude |
| E25.af | &nbsp;&nbsp;&nbsp;&nbsp;["The presentation's vehicle is drawn over the bars outside the 4:3 picture; the vehicle decisions in DECISIONS.md"](tasks/E25-review-fixes/af-vehicle-bars/TASK.md) | ✅ | 20m | E25.ae | → claude |
| E25.ag | &nbsp;&nbsp;&nbsp;&nbsp;[Correct online penalties, field numbers and team previews between games](tasks/E25-review-fixes/ag-net-restarts/TASK.md) | ✅ | 60m | E25.af | → codex |
| E25.b | &nbsp;&nbsp;&nbsp;&nbsp;[Fixed menu keys (arrows, Enter, Backspace, Space) and no gamepad chatter](tasks/E25-review-fixes/b-menu-keys/TASK.md) | ✅ | 40m | E25.a | → claude |
| E25.c | &nbsp;&nbsp;&nbsp;&nbsp;[Minimap: small digits, hidden objects not marked](tasks/E25-review-fixes/c-minimap-marks/TASK.md) | ✅ | 40m | E25.b | → claude |
| E25.d | &nbsp;&nbsp;&nbsp;&nbsp;[Minibattle series keeps each side's kit over its matches](tasks/E25-review-fixes/d-series-kits/TASK.md) | ✅ | 30m | E25.c | → claude |
| E25.e | &nbsp;&nbsp;&nbsp;&nbsp;[Pause during set pieces (throw-ins, corners, goal kicks)](tasks/E25-review-fixes/e-pause-set-pieces/TASK.md) | ✅ | 45m | E25.d | → claude |
| E25.f | &nbsp;&nbsp;&nbsp;&nbsp;[The presentation's vehicle crosses the whole window](tasks/E25-review-fixes/f-vehicle-edge/TASK.md) | ✅ | 30m | E25.e | → claude |
| E25.g | &nbsp;&nbsp;&nbsp;&nbsp;[A human keeper keeps his control in set pieces (except his own goal kick)](tasks/E25-review-fixes/g-keeper-set-pieces/TASK.md) | ✅ | 45m | E25.f | → claude |
| E25.h | &nbsp;&nbsp;&nbsp;&nbsp;[Keeper bug: a human keeper's dive follows up/down held](tasks/E25-review-fixes/h-keeper-dive-side/TASK.md) | ✅ | 45m | E25.g | → claude |
| E25.i | &nbsp;&nbsp;&nbsp;&nbsp;[A goalkeeper taking a penalty kicks instead of catching](tasks/E25-review-fixes/i-keeper-kicks-penalty/TASK.md) | ✅ | 45m | E25.h | → claude |
| E25.j | &nbsp;&nbsp;&nbsp;&nbsp;[Corner kick: opponents stay out of the corner pocket until the ball is in play](tasks/E25-review-fixes/j-corner-guard/TASK.md) | ✅ | 60m | E25.i | → claude |
| E25.k | &nbsp;&nbsp;&nbsp;&nbsp;[The field shows the humans' numbers, as the minimap](tasks/E25-review-fixes/k-field-numbers/TASK.md) | ✅ | 60m | E25.j | → claude |
| E25.l | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay smoothness: a stress stand with bad links and wild pads, baseline numbers](tasks/E25-review-fixes/l-net-stress/TASK.md) | ✅ | 90m | E25.k | → claude |
| E25.m | &nbsp;&nbsp;&nbsp;&nbsp;[The server confirms a step as soon as every active human's input is in](tasks/E25-review-fixes/m-early-confirm/TASK.md) | ✅ | 60m | E25.l | → claude |
| E25.n | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay display pacing: no whole-queue drops, measured from the first drawn step](tasks/E25-review-fixes/n-display-pacing/TASK.md) | ✅ | 90m | E25.m | → claude |
| E25.o | &nbsp;&nbsp;&nbsp;&nbsp;[Input and Confirmed are sent again half a step later (one lost packet costs half a step)](tasks/E25-review-fixes/o-half-step-resend/TASK.md) | ✅ | 60m | E25.n | → claude |
| E25.p | &nbsp;&nbsp;&nbsp;&nbsp;[The client's lead is RTT/2 + jitter + a small margin, not rounded up to whole steps](tasks/E25-review-fixes/p-fractional-lead/TASK.md) | ✅ | 60m | E25.o | → claude |
| E25.q | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay half-time break on the game's locker room (captains' Тактика and В игру; the others watch)](tasks/E25-review-fixes/q-net-break-locker/TASK.md) | ✅ | 90m | E25.o | → claude |
| E25.r | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay break waiting screen in the game's style (ready / don't wait / leave)](tasks/E25-review-fixes/r-net-break-wait/TASK.md) | ✅ | 90m | E25.q | → claude |
| E25.s | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay match music chosen by the captains (both: one of the two at random; one: his; none: the field's default)](tasks/E25-review-fixes/s-net-captain-music/TASK.md) | ✅ | 90m | E25.q | → claude |
| E25.t | &nbsp;&nbsp;&nbsp;&nbsp;[Field tiles garbled after a goal sometimes (drawing only)](tasks/E25-review-fixes/t-goal-field-tiles/TASK.md) | ✅ | 60m |  | → claude |
| E25.u | &nbsp;&nbsp;&nbsp;&nbsp;[Fix the field tiles garbled after a goal (needs the developer's screenshot and conditions)](tasks/E25-review-fixes/u-goal-field-tiles-fix/TASK.md) | ✅ | 90m | E25.t | → claude |
| E25.v | &nbsp;&nbsp;&nbsp;&nbsp;[Show why a player only watches (other game pack), reset an emptied room at the result, keep the smoke's log apart](tasks/E25-review-fixes/v-net-watch-reason/TASK.md) | ✅ | 90m | E25.u | → claude |
| E25.w | &nbsp;&nbsp;&nbsp;&nbsp;["Security: a server's mod version must not escape the net-mods cache folder"](tasks/E25-review-fixes/w-mod-cache-path/TASK.md) | ✅ | 30m |  | → claude |
| E25.x | &nbsp;&nbsp;&nbsp;&nbsp;["Menu keys: Enter and Space confirm in menus even when the game bindings use them"](tasks/E25-review-fixes/x-menu-keys-bound/TASK.md) | ✅ | 30m |  | → claude |
| E25.y | &nbsp;&nbsp;&nbsp;&nbsp;["Start-up: the boot menu first, no title screen"](tasks/E25-review-fixes/y-boot-first/TASK.md) | ✅ | 45m |  | → claude |
| E25.z | &nbsp;&nbsp;&nbsp;&nbsp;["Intro: A skips as Start does"](tasks/E25-review-fixes/z-intro-skip-a/TASK.md) | ✅ | 15m | E25.y | → claude |
| E26 | **[Netplay visual smoothing (deferred until needed)](tasks/E26-net-smoothing/GROUP.md)** | ⏸ |  | E25 |  |
| E26.a | &nbsp;&nbsp;&nbsp;&nbsp;[Smooth remote-object corrections after a rollback (drawing only)](tasks/E26-net-smoothing/a-remote-correction-smoothing/TASK.md) | ⏸ | 120m | E25.o |  |
| E27 | **[Team editor revision from the developer's review (2026-12-15)](tasks/E27-editor-review/GROUP.md)** | ✅ |  | E7 |  |
| E27.a | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor: pinned new-team button over the team list, roster sprites on the Team tab, super preview off the Team tab](tasks/E27-editor-review/a-list-roster/TASK.md) | ✅ | 45m |  | → claude |
| E27.b | &nbsp;&nbsp;&nbsp;&nbsp;[Compact art template (v2): one shared block, per character only its distinct heads](tasks/E27-editor-review/b-compact-template/TASK.md) | ✅ | 90m | E27.a | → claude |
| E27.c | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor: "Супер-удары" tab with the supers list and an animated preview (kicker and ball with its frames)](tasks/E27-editor-review/c-supers-tab/TASK.md) | ✅ | 90m | E27.b | → claude |
| E27.d | &nbsp;&nbsp;&nbsp;&nbsp;[Super export: ball frames sprite sheet (PNG) and JSON (trajectory, power, phases)](tasks/E27-editor-review/d-super-export/TASK.md) | ✅ | 45m | E27.c | → claude |
| E27.e | &nbsp;&nbsp;&nbsp;&nbsp;[Custom super format and plan (phases with own values, own ball graphics) - design](tasks/E27-editor-review/e-custom-super-design/TASK.md) | ✅ | 60m | E27.d | → claude |
| E27.f | &nbsp;&nbsp;&nbsp;&nbsp;[Core per-match super table (chain, subtype, physics, timer, script by id; custom ids from $31; classic byte-equal)](tasks/E27-editor-review/f-core-super-table/TASK.md) | ✅ | 90m | E27.e | → claude |
| E27.g | &nbsp;&nbsp;&nbsp;&nbsp;[Custom supers in mods: super files, art PNG, character refs, registry, hashes, ModWriter](tasks/E27-editor-review/g-super-loader/TASK.md) | ✅ | 60m | E27.f | → claude |
| E27.h | &nbsp;&nbsp;&nbsp;&nbsp;[Editor: "Новый" super, phase editor with live preview, ball art import, assign to characters, save](tasks/E27-editor-review/h-editor-new-super/TASK.md) | ✅ | 90m | E27.g | → claude |
| E27.i | &nbsp;&nbsp;&nbsp;&nbsp;[Match draws custom supers' ball art (offline and netplay); net smoke with a custom super](tasks/E27-editor-review/i-match-super-art/TASK.md) | ✅ | 60m | E27.h | → claude |
| E27.j | &nbsp;&nbsp;&nbsp;&nbsp;[Super preview kicker faces the goal (mirrored like the match)](tasks/E27-editor-review/j-preview-facing/TASK.md) | ✅ | 20m | E27.i | → claude |
| E27.k | &nbsp;&nbsp;&nbsp;&nbsp;[Art editor frame 26 shows the head only: draw its body](tasks/E27-editor-review/k-frame-body/TASK.md) | ✅ | 30m | E27.j | → claude |
| E27.l | &nbsp;&nbsp;&nbsp;&nbsp;[Editor tooltips with examples on the team and supers pages](tasks/E27-editor-review/l-tooltips/TASK.md) | ✅ | 45m | E27.k | → claude |
| E27.m | &nbsp;&nbsp;&nbsp;&nbsp;[Editor colour theme: visible checkboxes and distinct controls](tasks/E27-editor-review/m-editor-theme/TASK.md) | ✅ | 45m | E27.l | → claude |
| E27.n | &nbsp;&nbsp;&nbsp;&nbsp;[Build the client from the Godot editor with the system .NET SDK](tasks/E27-editor-review/n-godot-editor-build/TASK.md) | ✅ | 30m |  | → claude |
| E27.o | &nbsp;&nbsp;&nbsp;&nbsp;[Template shared block: show each head group with a body](tasks/E27-editor-review/o-template-frame-body/TASK.md) | ✅ | 45m | E27.k | → claude |
| E27.p | &nbsp;&nbsp;&nbsp;&nbsp;[Super JSON with comments: how phases work and where the sprites come from](tasks/E27-editor-review/p-super-json-comments/TASK.md) | ✅ | 90m | E27.h | → claude |
| E27.q | &nbsp;&nbsp;&nbsp;&nbsp;[Team tab: the super column's list picks the wrong super with the mouse](tasks/E27-editor-review/q-super-list-mouse/TASK.md) | ✅ | 30m | E27.h | → claude |
| E27.r | &nbsp;&nbsp;&nbsp;&nbsp;[Direct colour selection, reversible palette previews and in-editor skill frame painting](tasks/E27-editor-review/r-palette/TASK.md) | ✅ | 55m | E27.q, E35.c | → codex |
| E27.s | &nbsp;&nbsp;&nbsp;&nbsp;[Pixel tools, selection and skill animation timeline](tasks/E27-editor-review/s-animation/TASK.md) | ✅ | 55m | E27.r | → codex |
| E27.t | &nbsp;&nbsp;&nbsp;&nbsp;[Editable player bodies and persistent pixel layers](tasks/E27-editor-review/t-layers/TASK.md) | ✅ | 55m | E27.s | → codex |
| E28 | **[Bot levels Medium and Hard (T358's bot speed $070B)](tasks/E28-bot-levels/GROUP.md)** | ✅ |  | E14 |  |
| E28.a | &nbsp;&nbsp;&nbsp;&nbsp;[Medium and Hard bots: T358's bot speed patches in Core, names](tasks/E28-bot-levels/a-medium-hard/TASK.md) | ✅ | 60m | E14.d | → claude |
| E28.b | &nbsp;&nbsp;&nbsp;&nbsp;[Client weather smoke: refused start by a computer formation, play with Hard bots](tasks/E28-bot-levels/b-smoke-refusal/TASK.md) | ✅ | 10m | E28.a | → claude |
| E28.c | &nbsp;&nbsp;&nbsp;&nbsp;[Keepers at Medium/Hard read a shot (B in the right frame) with the catch rate as the level's regulator](tasks/E28-bot-levels/c-keeper-decisions/TASK.md) | ✅ | 90m | E28.a | → claude |
| E28.d | &nbsp;&nbsp;&nbsp;&nbsp;[Hard keepers close the blind spots (near post, far corner, ball behind), measured](tasks/E28-bot-levels/d-keeper-blind-spots/TASK.md) | ✅ | 90m | E28.c | → claude |
| E28.e | &nbsp;&nbsp;&nbsp;&nbsp;[Bots read the game and change tactics by level](tasks/E28-bot-levels/e-tactics/TASK.md) | ✅ | 120m | E28.c | → claude |
| E29 | **["Server administration: web panel and CLI over a local admin API"](tasks/E29-server-admin/GROUP.md)** | ✅ |  | E5, E24 |  |
| E29.a | &nbsp;&nbsp;&nbsp;&nbsp;[Admin API design: docs/ADMIN.md](tasks/E29-server-admin/a-design/TASK.md) | ✅ | 45m | E25.w | → claude |
| E29.b | &nbsp;&nbsp;&nbsp;&nbsp;["Game.Net: admin snapshot of a room"](tasks/E29-server-admin/b-admin-snapshot/TASK.md) | ✅ | 60m | E29.a | → claude |
| E29.c | &nbsp;&nbsp;&nbsp;&nbsp;["Game.Net: admin player actions"](tasks/E29-server-admin/c-player-actions/TASK.md) | ✅ | 60m | E29.b | → claude |
| E29.d | &nbsp;&nbsp;&nbsp;&nbsp;["Game.Net: admin room and match actions"](tasks/E29-server-admin/d-room-actions/TASK.md) | ✅ | 60m | E29.c | → claude |
| E29.e | &nbsp;&nbsp;&nbsp;&nbsp;["Game.Server: HTTP admin host on loopback"](tasks/E29-server-admin/e-http-host/TASK.md) | ✅ | 60m | E29.b | → claude |
| E29.f | &nbsp;&nbsp;&nbsp;&nbsp;["Game.Server: action endpoints, bans and live config"](tasks/E29-server-admin/f-bans-live-config/TASK.md) | ✅ | 60m | E29.d, E29.e | → claude |
| E29.g | &nbsp;&nbsp;&nbsp;&nbsp;["Web panel: status, players and log (read-only)"](tasks/E29-server-admin/g-panel-status/TASK.md) | ✅ | 60m | E29.f | → claude |
| E29.h | &nbsp;&nbsp;&nbsp;&nbsp;["Web panel: actions with confirmations"](tasks/E29-server-admin/h-panel-actions/TASK.md) | ✅ | 60m | E29.g, E29.i | → claude |
| E29.i | &nbsp;&nbsp;&nbsp;&nbsp;["Announcements: protocol 7 ServerNotice, shutdown countdown, client banner"](tasks/E29-server-admin/i-server-notices/TASK.md) | ✅ | 60m | E29.d, E29.g, E25.w | → claude |
| E29.j | &nbsp;&nbsp;&nbsp;&nbsp;["CLI: Kunio.Game.Server admin <command>"](tasks/E29-server-admin/j-admin-cli/TASK.md) | ✅ | 60m | E29.i | → claude |
| E29.k | &nbsp;&nbsp;&nbsp;&nbsp;["Deploy: SSH tunnel guide, Docker, systemd, release archive"](tasks/E29-server-admin/k-deploy/TASK.md) | ✅ | 45m | E29.h, E29.j | → claude |
| E29.l | &nbsp;&nbsp;&nbsp;&nbsp;["Smoke: a server with bot clients driven through the admin CLI"](tasks/E29-server-admin/l-admin-smoke/TASK.md) | ✅ | 45m | E29.h, E29.j | → claude |
| E3 | **[Start a match without a Mesen capture](tasks/E3-match-start/GROUP.md)** | ✅ |  |  |  |
| E3.1 | &nbsp;&nbsp;&nbsp;&nbsp;**[Surveys: boot-to-kickoff chain and option bytes](tasks/E3-match-start/E3.1-survey/GROUP.md)** | ✅ |  |  |  |
| E3.1.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Survey: from the menus to the first kickoff](tasks/E3-match-start/E3.1-survey/a-init-chain/TASK.md) | ✅ | 60m |  |  |
| E3.1.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Survey: RAM bytes that define a match](tasks/E3-match-start/E3.1-survey/b-options-map/TASK.md) | ✅ | 45m |  |  |
| E3.2 | &nbsp;&nbsp;&nbsp;&nbsp;[MatchOptions model and ClassicMatch.NewMatch](tasks/E3-match-start/E3.2-options-api/TASK.md) | ✅ | 60m | E3.1 |  |
| E3.3 | &nbsp;&nbsp;&nbsp;&nbsp;**[Port the match initialisation (leaves from E3.1.a)](tasks/E3-match-start/E3.3-init-port/GROUP.md)** | ✅ |  | E3.1.a |  |
| E3.3.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Port menu roster and condition defaults](tasks/E3-match-start/E3.3-init-port/a-menu-defaults/TASK.md) | ✅ | 45m |  |  |
| E3.3.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Port initial environment table selection](tasks/E3-match-start/E3.3-init-port/b-environment/TASK.md) | ✅ | 60m |  |  |
| E3.3.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Port match reset and initial rain parameter](tasks/E3-match-start/E3.3-init-port/c-match-reset/TASK.md) | ✅ | 45m | E3.3.b |  |
| E3.3.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Compose the verified final gameplay transition](tasks/E3-match-start/E3.3-init-port/d-final-transition/TASK.md) | ✅ | 60m |  |  |
| E3.3.e | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Resolve inherited startup state and seed profile](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/TASK.md) | ✅ | 60m | E3.3.e.1, E3.3.e.2 |  |
| E3.3.e.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Inventory and split the native menu path from power-on to the first kickoff](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/TASK.md) | ✅ | 60m |  | → claude |
| E3.3.e.1.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Power-on and runtime setup (07:FD8F..FE0D, C3D4..C477)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/a-power-on/TASK.md) | ✅ | 60m |  | → claude |
| E3.3.e.1.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Title screen sub-screens 0..3 and B (02:AA88, AAD9, AB78, ABDE, ABCE)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/b-title-setup/TASK.md) | ✅ | 60m | E3.3.e.1.a | → claude |
| E3.3.e.1.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Title sub-screens 8 and 9 (02:AC43, ACA9): Start pressed, leaving the title](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/c-title-exit/TASK.md) | ✅ | 60m | E3.3.e.1.b | → claude |
| E3.3.e.1.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Title sub-screen A (02:ACBD): transition into the menus](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/d-title-menu-entry/TASK.md) | ✅ | 60m | E3.3.e.1.c | → claude |
| E3.3.e.1.e | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Title attract demo (02:ABFE, sub-screen 4) and the demo-mode gate 07:C4DB](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/e-title-attract/TASK.md) | ✅ | 60m | E3.3.e.1.d | → claude |
| E3.3.e.1.f | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 1 helpers (05:8355, 8593, 860C, 863A, 8673, 868F, B913, B9AF, B9BD)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/f-menu1-helpers/TASK.md) | ✅ | 60m | E3.3.e.1.a | → claude |
| E3.3.e.1.g | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 1 handler (05:8338, $59 = 1 / $81)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/g-menu1/TASK.md) | ✅ | 60m | E3.3.e.1.f | → claude |
| E3.3.e.1.h | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 2 helpers (05:8731, 87DC)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/h-menu2-helpers/TASK.md) | ✅ | 60m | E3.3.e.1.a | → claude |
| E3.3.e.1.i | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 2 handler (05:871A, $59 = 2 / $82)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/i-menu2/TASK.md) | ✅ | 60m | E3.3.e.1.h | → claude |
| E3.3.e.1.j | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 3 (05:8DBC, $59 = 3 / $83)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/j-menu3/TASK.md) | ✅ | 60m | E3.3.e.1.a | → claude |
| E3.3.e.1.k | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 5 (05:8ABE, $59 = 5 / $85)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/k-menu5/TASK.md) | ✅ | 60m | E3.3.e.1.a | → claude |
| E3.3.e.1.l | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 6 helpers (05:9396, 94C2)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/l-menu6-helpers/TASK.md) | ✅ | 60m | E3.3.e.1.a | → claude |
| E3.3.e.1.m | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen 6 handler (05:9357, $59 = 6 / $86)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/m-menu6/TASK.md) | ✅ | 60m | E3.3.e.1.l | → claude |
| E3.3.e.1.n | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu sub-screen E (05:B2B2, $59 = $0E)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/n-menuE/TASK.md) | ✅ | 60m | E3.3.e.1.a | → claude |
| E3.3.e.1.o | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Native title and menus in the main loop (screen 1 → far $18, screen 2 subs 0..3, 5, 6, C, E)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/o-integration/TASK.md) | ✅ | 60m | E3.3.e.1.b, E3.3.e.1.c, E3.3.e.1.d, E3.3.e.1.g, E3.3.e.1.i, E3.3.e.1.j, E3.3.e.1.k, E3.3.e.1.m, E3.3.e.1.n | → claude |
| E3.3.e.1.p | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Title sub-screen 7 after the attract demo (02:ACF8 → AEF7 kick scripts)](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/p-title-demo-kick/TASK.md) | ✅ | 60m | E3.3.e.1.d, E3.3.e.1.e | → claude |
| E3.3.e.2 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Accept the inherited startup profile after the native menu ports](tasks/E3-match-start/E3.3-init-port/e-inherited-profile/b-profile-acceptance/TASK.md) | ✅ | 60m | E3.3.e.1, E3.3.e.1.o | → claude |
| E3.3.f | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Build the first-kickoff-entry state from verified startup components](tasks/E3-match-start/E3.3-init-port/f-state-builder/TASK.md) | ✅ | 60m | E3.2, E3.3.a, E3.3.c, E3.3.d, E3.3.e, E3.3.e.1, E3.3.e.2, E3.3.g, E3.4 | → claude |
| E3.3.g | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Port terminal menu side effects before kickoff entry](tasks/E3-match-start/E3.3-init-port/g-menu-tail/TASK.md) | ✅ | 60m |  |  |
| E3.4 | &nbsp;&nbsp;&nbsp;&nbsp;[Reference captures from power-on to the first kickoff entry (Mesen)](tasks/E3-match-start/E3.4-start-capture/TASK.md) | ✅ | 60m | E3.1.a | → claude |
| E3.5 | &nbsp;&nbsp;&nbsp;&nbsp;[Server command: play a headless match from options](tasks/E3-match-start/E3.5-server-play/TASK.md) | ✅ | 45m | E3.3.f | → claude |
| E3.6 | &nbsp;&nbsp;&nbsp;&nbsp;[Start, half-time and results screens drawn like the ROM and Mesen](tasks/E3-match-start/E3.6-screens-check/TASK.md) | ✅ | 60m | E3.3.f | → claude |
| E30 | **["Netplay versions: the server offers its version; spectator role; waiting screens"](tasks/E30-updates-spectators/GROUP.md)** | ✅ |  | E5, E24 |  |
| E30.a | &nbsp;&nbsp;&nbsp;&nbsp;["Design: updates through the server, spectator role, waiting screens"](tasks/E30-updates-spectators/a-design/TASK.md) | ✅ | 60m |  | → claude |
| E30.b | &nbsp;&nbsp;&nbsp;&nbsp;["Protocol 8: frozen handshake floor, extension tails, update and spectator messages"](tasks/E30-updates-spectators/b-protocol-8/TASK.md) | ✅ | 60m | E30.a |  |
| E30.c | &nbsp;&nbsp;&nbsp;&nbsp;["Server: spectator role (choice, limit, mid-match join, list ↔ spectators)"](tasks/E30-updates-spectators/c-server-spectators/TASK.md) | ✅ | 60m | E30.b |  |
| E30.d | &nbsp;&nbsp;&nbsp;&nbsp;["Client: spectator flow (join choice, lobby, badge, match view)"](tasks/E30-updates-spectators/d-client-spectators/TASK.md) | ✅ | 60m | E30.c, E30.e |  |
| E30.e | &nbsp;&nbsp;&nbsp;&nbsp;["Client: animated waiting screen (locker room figures, spinning ball loader)"](tasks/E30-updates-spectators/e-waiting-screen/TASK.md) | ✅ | 60m | E30.a |  |
| E30.f | &nbsp;&nbsp;&nbsp;&nbsp;["Release manifests: manifest.json per component in Build-Release.ps1, PackageManifest reader"](tasks/E30-updates-spectators/f-release-manifests/TASK.md) | ✅ | 60m | E30.a |  |
| E30.g | &nbsp;&nbsp;&nbsp;&nbsp;["Server: --update <dir>, UpdateOffer and package transfer"](tasks/E30-updates-spectators/g-server-offer/TASK.md) | ✅ | 60m | E30.c, E30.f |  |
| E30.h | &nbsp;&nbsp;&nbsp;&nbsp;["Client: offer dialog, download with progress, verification, staging"](tasks/E30-updates-spectators/h-client-download/TASK.md) | ✅ | 60m | E30.g, E30.d |  |
| E30.i | &nbsp;&nbsp;&nbsp;&nbsp;["Kunio.Updater: install side by side, restart with --join, newest installed start"](tasks/E30-updates-spectators/i-updater/TASK.md) | ✅ | 60m | E30.h |  |
| E30.j | &nbsp;&nbsp;&nbsp;&nbsp;["Info spectator: RoomInfo from the server, the client info screen"](tasks/E30-updates-spectators/j-info-spectator/TASK.md) | ✅ | 60m | E30.d, E30.g, E30.h |  |
| E30.k | &nbsp;&nbsp;&nbsp;&nbsp;["Smoke: an old-version bot declines and watches, another accepts and stages the update"](tasks/E30-updates-spectators/k-smoke/TASK.md) | ✅ | 60m | E30.d, E30.h, E30.i, E30.j, E30.l |  |
| E30.l | &nbsp;&nbsp;&nbsp;&nbsp;["Client: show the waiting screen where players wait"](tasks/E30-updates-spectators/l-waiting-wiring/TASK.md) | ✅ | 60m | E30.d, E30.e |  |
| E30.m | &nbsp;&nbsp;&nbsp;&nbsp;["Client download: request timeout and background inflate"](tasks/E30-updates-spectators/m-download-robustness/TASK.md) | ✅ | 60m | E30.h |  |
| E30.n | &nbsp;&nbsp;&nbsp;&nbsp;["Update dialog: stall text and retry label; timeout rule in UPDATES.md"](tasks/E30-updates-spectators/n-stall-dialog/TASK.md) | ✅ | 15m | E30.m |  |
| E30.o | &nbsp;&nbsp;&nbsp;&nbsp;["Netplay smoke: held break with a dropped player, a room mod the client lacks, the Watch overlay"](tasks/E30-updates-spectators/o-smoke-break-mod/TASK.md) | ✅ | 60m | E30.l, E30.k |  |
| E30.p | &nbsp;&nbsp;&nbsp;&nbsp;["Release check: two builds of different versions over real UDP (offer, download, restart, --join)"](tasks/E30-updates-spectators/p-two-build-run/TASK.md) | ✅ | 60m | E30.k, E30.m, E30.n |  |
| E30.q | &nbsp;&nbsp;&nbsp;&nbsp;["Listen server: deflate the own install only when hosting, offer it when ready"](tasks/E30-updates-spectators/q-lazy-host-deflate/TASK.md) | ✅ | 45m | E30.h |  |
| E30.r | &nbsp;&nbsp;&nbsp;&nbsp;["Update dialog: show what will really be downloaded, not the whole packages"](tasks/E30-updates-spectators/r-real-size/TASK.md) | ✅ | 60m | E30.m, E30.n, E30.p |  |
| E30.s | &nbsp;&nbsp;&nbsp;&nbsp;["Update download speed: measure what limits it and reach the server's limit"](tasks/E30-updates-spectators/s-download-speed/TASK.md) | ✅ | 60m | E30.p, E30.r |  |
| E30.t | &nbsp;&nbsp;&nbsp;&nbsp;["Build-Release.ps1 waits up to 15 minutes after a finished export"](tasks/E30-updates-spectators/t-build-hang/TASK.md) | ✅ | 30m | E30.p |  |
| E30.u | &nbsp;&nbsp;&nbsp;&nbsp;["Watch overlay and downloads: cut footer, mod team names, figures, KB progress; remove PrepareOwnUpdates"](tasks/E30-updates-spectators/u-watch-polish/TASK.md) | ✅ | 60m | E30.o, E30.q, E30.r |  |
| E30.v | &nbsp;&nbsp;&nbsp;&nbsp;["A server with an edited server.conf still offers its own packages: ship server.default.conf in the manifest, create server.conf on the first run"](tasks/E30-updates-spectators/v-server-conf-package/TASK.md) | ✅ | 45m | E30.f, E30.g, E30.u |  |
| E31 | **["Network menu: saved connection configs, clipboard paste, local netplay debug mode with bots"](tasks/E31-net-menu/GROUP.md)** | ✅ |  | E5, E22.l, E24, E30.d |  |
| E31.a | &nbsp;&nbsp;&nbsp;&nbsp;["Network menu: several saved connection configs (Конфигурация №N, Left/Right, save/delete)"](tasks/E31-net-menu/a-configs/TASK.md) | ✅ | 90m |  | → claude |
| E31.b | &nbsp;&nbsp;&nbsp;&nbsp;["Network menu: paste from the clipboard (Ctrl+V and the paste offer when typing starts)"](tasks/E31-net-menu/b-clipboard/TASK.md) | ✅ | 60m | E31.a | → claude |
| E31.c | &nbsp;&nbsp;&nbsp;&nbsp;["LagTransport: an ITransport wrapper with ping, jitter and loss changeable at run time"](tasks/E31-net-menu/c-lag-transport/TASK.md) | ✅ | 60m |  | → claude |
| E31.d | &nbsp;&nbsp;&nbsp;&nbsp;["PadBot: a simple pad AI for a network client (run to the ball, dribble, shoot, pass)"](tasks/E31-net-menu/d-pad-bot/TASK.md) | ✅ | 90m |  | → claude |
| E31.e | &nbsp;&nbsp;&nbsp;&nbsp;["Debug mode screen: bots (1-11) with per-bot ping, jitter and loss; start a local room with them"](tasks/E31-net-menu/e-debug-start/TASK.md) | ✅ | 90m | E31.a, E31.c, E31.d | → claude |
| E31.f | &nbsp;&nbsp;&nbsp;&nbsp;["Debug room: the player decides for everybody in the lobby; ping and loss changed in the lobby"](tasks/E31-net-menu/f-debug-control/TASK.md) | ✅ | 90m | E31.e | → claude |
| E32 | **[Character skills as in T358](tasks/E32-t358-skills/GROUP.md)** | ✅ |  | E12, E7 |  |
| E32.a | &nbsp;&nbsp;&nbsp;&nbsp;[T358 skill patches - static model of the flags](tasks/E32-t358-skills/a-static/TASK.md) | ✅ | 60m |  |  |
| E32.b | &nbsp;&nbsp;&nbsp;&nbsp;[T358 skills on the machine - probe of the seven skills](tasks/E32-t358-skills/b-probe/TASK.md) | ✅ | 60m | E32.a |  |
| E32.c | &nbsp;&nbsp;&nbsp;&nbsp;[Core - T358 skill check (A03F) and its flags](tasks/E32-t358-skills/c-core-check/TASK.md) | ✅ | 60m | E32.b |  |
| E32.d | &nbsp;&nbsp;&nbsp;&nbsp;[Core - T358 skill moves (Drill hook, Krutyshka handler) and the shot from the ball](tasks/E32-t358-skills/d-core-moves/TASK.md) | ✅ | 60m | E32.c |  |
| E32.e | &nbsp;&nbsp;&nbsp;&nbsp;[A simple document of all character skills (Russian, for players)](tasks/E32-t358-skills/e-skills-doc/TASK.md) | ✅ | 30m | E7.y |  |
| E32.f | &nbsp;&nbsp;&nbsp;&nbsp;[The "Skills: Original / Hack" game setting, the host's value in netplay](tasks/E32-t358-skills/f-setting-netplay/TASK.md) | ✅ | 60m | E32.d |  |
| E32.g | &nbsp;&nbsp;&nbsp;&nbsp;[Input assist for the shot from the ball (wider A+B window, follow-up buffer) in Hack](tasks/E32-t358-skills/g-ball-shot-window/TASK.md) | ✅ | 60m | E32.f | → claude |
| E32.h | &nbsp;&nbsp;&nbsp;&nbsp;[Shot from the ball does not lift the ball in Hack (fix against the T358 machine)](tasks/E32-t358-skills/h-ball-shot-fix/TASK.md) | ✅ | 90m | E32.g | → claude |
| E32.i | &nbsp;&nbsp;&nbsp;&nbsp;[Hack - A/B on the ball shoot without the jump](tasks/E32-t358-skills/i-on-ball-shot/TASK.md) | ✅ | 60m | E32.h |  |
| E32.j | &nbsp;&nbsp;&nbsp;&nbsp;[Hack - kick and pass while standing on the ball](tasks/E32-t358-skills/j-standing-on-ball/TASK.md) | ✅ | 60m | E32.i | → codex |
| E32.k | &nbsp;&nbsp;&nbsp;&nbsp;[Investigate missed shots during high-ball reception](tasks/E32-t358-skills/k-reception/TASK.md) | ✅ | 45m | E32.j | → codex |
| E32.l | &nbsp;&nbsp;&nbsp;&nbsp;[Complete human shots, passes and pass-shots during running reception in Hack](tasks/E32-t358-skills/l-juggle-release/TASK.md) | ✅ | 45m | E32.k | → codex |
| E32.m | &nbsp;&nbsp;&nbsp;&nbsp;[Trigger the jumping knee with A during an elbow strike or slide in Hack](tasks/E32-t358-skills/m-knee-input/TASK.md) | ✅ | 45m | E32.l | → codex |
| E32.n | &nbsp;&nbsp;&nbsp;&nbsp;[Prioritize ball carrier input over team requests in online play](tasks/E32-t358-skills/n-net-owner-input/TASK.md) | ✅ | 45m | E32.m | → codex |
| E33 | **[Match statistics and broadcast](tasks/E33-match-stats/GROUP.md)** | ◐ |  | E32 |  |
| E33.a | &nbsp;&nbsp;&nbsp;&nbsp;[Record match events, participation and statistics for broadcast](tasks/E33-match-stats/a-referee/TASK.md) | ✅ | 60m | E32.j | → codex |
| E33.b | &nbsp;&nbsp;&nbsp;&nbsp;[Triage seven pre-existing test failures reproduced during referee verification](tasks/E33-match-stats/b-baseline/TASK.md) | ☐ ▶ | 45m | E33.a | → claude |
| E33.c | &nbsp;&nbsp;&nbsp;&nbsp;[Live HUD commentary, wind and ROM stoppage time](tasks/E33-match-stats/c-commentator/TASK.md) | ✅ | 60m | E33.a, E22.r | → codex |
| E33.d | &nbsp;&nbsp;&nbsp;&nbsp;[Verify restart pictures and add expressive calls with network player names](tasks/E33-match-stats/d-live-calls/TASK.md) | ✅ | 60m | E33.c | → codex |
| E33.e | &nbsp;&nbsp;&nbsp;&nbsp;[Show series wins alongside the game score in match HUDs](tasks/E33-match-stats/e-series-score/TASK.md) | ✅ | 30m | E33.d | → codex |
| E33.f | &nbsp;&nbsp;&nbsp;&nbsp;[Use the full classic HUD band under the field](tasks/E33-match-stats/f-compact-height/TASK.md) | ✅ | 30m | E33.e | → codex |
| E33.g | &nbsp;&nbsp;&nbsp;&nbsp;[Draw a clean weather-independent minimap on the match HUD](tasks/E33-match-stats/g-minimap/TASK.md) | ✅ | 45m | E33.f | → codex |
| E33.h | &nbsp;&nbsp;&nbsp;&nbsp;[Animate the commentator at the end of each half and react to close finishes](tasks/E33-match-stats/h-emotions/TASK.md) | ✅ | 55m | E33.d, E22.ac | → codex |
| E33.i | &nbsp;&nbsp;&nbsp;&nbsp;[Name the ball carrier in quiet stretches of play](tasks/E33-match-stats/i-possession/TASK.md) | ✅ | 45m | E33.h | → codex |
| E34 | **[Experimental Mednafen rooms for native clients](tasks/E34-mednafen/GROUP.md)** | ✅ |  | E31, E30 |  |
| E34.a | &nbsp;&nbsp;&nbsp;&nbsp;[Experimental native netplay via Mednafen-Server in the network menu](tasks/E34-mednafen/a-relay/TASK.md) | ✅ | 60m | E31, E30 | → codex |
| E34.b | &nbsp;&nbsp;&nbsp;&nbsp;[Reduce Mednafen traffic and support a dedicated room authority](tasks/E34-mednafen/b-host/TASK.md) | ✅ | 60m | E34.a | → codex |
| E34.c | &nbsp;&nbsp;&nbsp;&nbsp;[Single Mednafen play action and listen host succession](tasks/E34-mednafen/c-play/TASK.md) | ✅ | 60m | E34.b | → codex |
| E35 | **[Phase-based custom character skills](tasks/E35-custom-skills/GROUP.md)** | ✅ |  | E32, E27 |  |
| E35.a | &nbsp;&nbsp;&nbsp;&nbsp;[Create phase-based skills in the team editor and play them in a match](tasks/E35-custom-skills/a-editor/TASK.md) | ✅ | 60m | E32.j, E27.h | → codex |
| E35.b | &nbsp;&nbsp;&nbsp;&nbsp;[Jump phases, aerial skills and interruption by player contact](tasks/E35-custom-skills/b-air/TASK.md) | ✅ | 55m | E35.a | → codex |
| E35.c | &nbsp;&nbsp;&nbsp;&nbsp;[Author attack and protection phases, bot actions, sounds and visual effects](tasks/E35-custom-skills/c-contact/TASK.md) | ✅ | 55m | E35.b | → codex |
| E36 | **[Classic career and New Challenge](tasks/E36-career/GROUP.md)** | ✅ |  |  |  |
| E36.a | &nbsp;&nbsp;&nbsp;&nbsp;[Start the single-player classic Japan career from the boot menu](tasks/E36-career/a-classic/TASK.md) | ✅ | 60m |  | → codex |
| E36.b | &nbsp;&nbsp;&nbsp;&nbsp;[Add gifts, equipment, player profiles and meeting calls](tasks/E36-career/b-items/TASK.md) | ✅ | 60m | E36.a | → codex |
| E36.c | &nbsp;&nbsp;&nbsp;&nbsp;[Finish the offline classic season from setup through the cup and endings](tasks/E36-career/c-season/TASK.md) | ✅ | 60m | E36.b | → codex |
| E36.d | &nbsp;&nbsp;&nbsp;&nbsp;[Distinguish the two teams on the classic career pitch](tasks/E36-career/d-field-kits/TASK.md) | ✅ | 30m | E36.c | → codex |
| E36.e | &nbsp;&nbsp;&nbsp;&nbsp;[Play a shared Japan season with six network players](tasks/E36-career/e-network/TASK.md) | ✅ | 60m | E36.d | → codex |
| E36.f | &nbsp;&nbsp;&nbsp;&nbsp;[Share captain saves and manage a cooperative squad](tasks/E36-career/f-coop/TASK.md) | ✅ | 60m | E36.e | → codex |
| E36.g | &nbsp;&nbsp;&nbsp;&nbsp;[Verify the numbered career round translations](tasks/E36-career/g-round-text/TASK.md) | ✅ | 15m | E36.f | → codex |
| E37 | **[Security hardening for online play and updates](tasks/E37-security/GROUP.md)** | ✅ |  |  |  |
| E37.1 | &nbsp;&nbsp;&nbsp;&nbsp;**[Verify the origin of executable updates](tasks/E37-security/01-updates/GROUP.md)** | ✅ |  | E37.a |  |
| E37.1.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Define publisher trust and plan signing and verification](tasks/E37-security/01-updates/a-trust/TASK.md) | ✅ | 50m | E37.a | → codex |
| E37.1.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Sign release manifests and verify community publisher keys](tasks/E37-security/01-updates/b-sign/TASK.md) | ✅ | 55m | E37.1.a | → codex |
| E37.1.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Enforce publisher trust before staging, installation and client launch](tasks/E37-security/01-updates/c-verify/TASK.md) | ✅ | 60m | E37.1.b | → codex |
| E37.1.c.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Recheck the signed client entry in the standalone updater](tasks/E37-security/01-updates/c-verify/standalone/TASK.md) | ✅ | 25m | E37.1.c | → codex |
| E37.1.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Exercise signed and rejected updates across local release flows](tasks/E37-security/01-updates/d-integration/TASK.md) | ✅ | 50m | E37.1.c | → codex |
| E37.2 | &nbsp;&nbsp;&nbsp;&nbsp;**[Protect direct client and server traffic](tasks/E37-security/02-transport/GROUP.md)** | ✅ |  | E37.a |  |
| E37.2.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Select a protected transport for direct play and plan compatibility tests](tasks/E37-security/02-transport/a-design/TASK.md) | ✅ | 55m | E37.a | → codex |
| E37.2.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Wrap UDP datagrams with maintained DTLS and test local sessions](tasks/E37-security/02-transport/b-dtls/TASK.md) | ✅ | 60m | E37.2.a | → codex |
| E37.2.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Require protected direct sessions on all game endpoints](tasks/E37-security/02-transport/c-direct/TASK.md) | ✅ | 60m | E37.2.b | → codex |
| E37.2.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Measure direct transport delivery under latency and packet loss](tasks/E37-security/02-transport/d-interop/TASK.md) | ✅ | 40m | E37.2.c | → codex |
| E37.a | &nbsp;&nbsp;&nbsp;&nbsp;[Plan and prioritise defensive work for online play](tasks/E37-security/a-plan/TASK.md) | ✅ | 20m |  | → codex |
| E37.b | &nbsp;&nbsp;&nbsp;&nbsp;[Keep player addresses private and test nickname limits](tasks/E37-security/b-privacy/TASK.md) | ✅ | 45m | E37.a | → codex |
| E37.c | &nbsp;&nbsp;&nbsp;&nbsp;[Separate lobby host assignment from display names](tasks/E37-security/c-host/TASK.md) | ✅ | 55m | E37.a | → codex |
| E37.c.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Remove retired name-based host options from deployment examples](tasks/E37-security/c-host/migration/TASK.md) | ✅ | 15m | E37.c | → codex |
| E37.d | &nbsp;&nbsp;&nbsp;&nbsp;[Protect saved room keys and support forgetting them](tasks/E37-security/d-profiles/TASK.md) | ✅ | 60m | E37.a | → codex |
| E37.e | &nbsp;&nbsp;&nbsp;&nbsp;[Check server resource limits and cleanup with local tests](tasks/E37-security/e-limits/TASK.md) | ✅ | 55m | E37.a | → codex |
| E37.e.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Bound retained authentication state and pending admin commands](tasks/E37-security/e-limits/bounds/TASK.md) | ✅ | 55m | E37.e | → codex |
| E37.f | &nbsp;&nbsp;&nbsp;&nbsp;[Summarise security evidence and outstanding release risks](tasks/E37-security/f-review/TASK.md) | ✅ | 40m | E37.1, E37.2, E37.b, E37.c, E37.c.1, E37.d, E37.e, E37.e.1, E37.f.1 | → codex |
| E37.f.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Verify Windows key protection and track the generated client UID](tasks/E37-security/f-review/windows/TASK.md) | ✅ | 15m | E37.d | → codex |
| E37.g | &nbsp;&nbsp;&nbsp;&nbsp;[Animate connection waits and version checks in the game UI](tasks/E37-security/g-loader/TASK.md) | ✅ | 55m | E37.f, E37.g.1 | → codex |
| E37.g.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Supply the release smoke name without reading a saved profile](tasks/E37-security/g1-smoke-name/TASK.md) | ✅ | 10m | E37.f | → codex |
| E38 | **[Selectable match simulation rate](tasks/E38-simulation-rate/GROUP.md)** | ✅ |  | E32 |  |
| E38.a | &nbsp;&nbsp;&nbsp;&nbsp;[Choose 20, 30 or 60 Hz for match simulation](tasks/E38-simulation-rate/a-rate/TASK.md) | ✅ | 60m |  | → codex |
| E39 | **[Music library and content editor](tasks/E39-music/GROUP.md)** | ✅ |  | E38 |  |
| E39.a | &nbsp;&nbsp;&nbsp;&nbsp;[Import, choose and play local NSF music](tasks/E39-music/a-library/TASK.md) | ✅ | 60m | E38.a | → codex |
| E39.a.1 | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Observe sound requests for an independent effects mix](tasks/E39-music/a-library/observer/TASK.md) | ✅ | 10m | E38.a | → codex |
| E4 | **[Offline Godot client (4 local pads, classic picture and sound)](tasks/E4-client/GROUP.md)** | ✅ |  |  |  |
| E4.0 | &nbsp;&nbsp;&nbsp;&nbsp;[Scaffold Game.Presentation and its test project](tasks/E4-client/E4.0-presentation-scaffold/TASK.md) | ✅ | 30m |  |  |
| E4.1 | &nbsp;&nbsp;&nbsp;&nbsp;[Survey the presentation code and split into tasks](tasks/E4-client/E4.1-presentation-survey/TASK.md) | ✅ | 60m |  |  |
| E4.2 | &nbsp;&nbsp;&nbsp;&nbsp;**[Software NES PPU renderer](tasks/E4-client/E4.2-software-ppu/GROUP.md)** | ✅ |  | E4.0 |  |
| E4.2.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[PPU state model and background rendering](tasks/E4-client/E4.2-software-ppu/a-background/TASK.md) | ✅ | 60m |  |  |
| E4.2.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Sprite rendering](tasks/E4-client/E4.2-software-ppu/b-sprites/TASK.md) | ✅ | 60m |  |  |
| E4.2.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Compare rendered frames with Mesen](tasks/E4-client/E4.2-software-ppu/c-mesen-frames/TASK.md) | ✅ | 60m | E4.2.a, E4.2.b |  |
| E4.2.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Mid-frame raster events and the HUD split scanline](tasks/E4-client/E4.2-software-ppu/d-hud-split/TASK.md) | ✅ | 60m | E4.2.c |  |
| E4.3 | &nbsp;&nbsp;&nbsp;&nbsp;**[Port the presentation code (frame code of the original)](tasks/E4-client/E4.3-presentation-port/GROUP.md)** | ✅ |  | E4.1 |  |
| E4.3.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[CPU-side PPU/MMC3 register interface for ported code](tasks/E4-client/E4.3-presentation-port/a-ppu-bus/TASK.md) | ✅ | 45m | E4.2.a |  |
| E4.3.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[NMI frame composition (07:FBBB, FBDF, FC3D, FCC1..FCD8)](tasks/E4-client/E4.3-presentation-port/b-nmi-frame/TASK.md) | ✅ | 60m | E4.3.p, E4.3.e, E4.3.f, E4.3.r, E4.3.s | → claude |
| E4.3.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[VRAM upload queues and HUD rows (07:EFE5, D61A/D6CF, F340)](tasks/E4-client/E4.3-presentation-port/c-vram-queues/TASK.md) | ✅ | 60m |  | → claude |
| E4.3.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Field tile columns of frame 0 (07:F0CE..F160)](tasks/E4-client/E4.3-presentation-port/d-field-columns/TASK.md) | ✅ | 45m |  | → claude |
| E4.3.e | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Weather particles I (07:D993, 07:D891)](tasks/E4-client/E4.3-presentation-port/e-weather-a/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.f | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Weather particles II (07:DB78)](tasks/E4-client/E4.3-presentation-port/f-weather-b/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.g | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Objects to OAM (far $01 → 04:8031)](tasks/E4-client/E4.3-presentation-port/g-sprites-oam/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.h | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Sprite flicker, background bank, HUD buffer (far $11, 07:DE0B, 07:F3A5)](tasks/E4-client/E4.3-presentation-port/h-sprite-misc/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.i | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Graphics streaming into the queues (07:DE47, E15B)](tasks/E4-client/E4.3-presentation-port/i-graphics-stream/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.j | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Field name tables after a screen change (07:E3D9, E481..E5A1)](tasks/E4-client/E4.3-presentation-port/j-name-tables/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.k | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Field setup name-table text (far $03 → 03:A995)](tasks/E4-client/E4.3-presentation-port/k-setup-text/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.l | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Screen loader: compressed name tables (07:E8E6, E9D2, E9F9)](tasks/E4-client/E4.3-presentation-port/l-name-table-decoder/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.m | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Core: per-NMI frame hook for the presentation](tasks/E4-client/E4.3-presentation-port/m-frame-hook/TASK.md) | ✅ | 45m |  | → claude |
| E4.3.n | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[ClassicPresentation: run a match and produce a frame per NMI](tasks/E4-client/E4.3-presentation-port/n-presentation-host/TASK.md) | ✅ | 60m | E4.3.b, E4.3.o, E4.3.g, E4.3.h, E4.3.i, E4.3.j, E4.3.k, E4.3.u, E4.3.m | → claude |
| E4.3.o | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[HUD split IRQ handler as a raster schedule (07:FCD9)](tasks/E4-client/E4.3-presentation-port/o-hud-split/TASK.md) | ✅ | 60m |  | → claude |
| E4.3.p | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[VRAM work dispatcher of the NMI (07:EFAD..EFE2)](tasks/E4-client/E4.3-presentation-port/p-vram-dispatch/TASK.md) | ✅ | 45m | E4.3.c, E4.3.w, E4.3.q | → claude |
| E4.3.q | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Menu footprints / far $04 (01:B0B9)](tasks/E4-client/E4.3-presentation-port/q-footprints/TASK.md) | ✅ | 60m |  | → claude |
| E4.3.r | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Weather particles III (07:DA81)](tasks/E4-client/E4.3-presentation-port/r-weather-c/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.s | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Weather particles IV (07:DCB1)](tasks/E4-client/E4.3-presentation-port/s-weather-d/TASK.md) | ✅ | 60m |  | → codex |
| E4.3.t | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Goal display of frame 0 (07:F166)](tasks/E4-client/E4.3-presentation-port/t-goal-display/TASK.md) | ✅ | 60m |  | → claude |
| E4.3.u | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Screen loader driver (07:E828, E8BA, E941, EC8F..ECCB)](tasks/E4-client/E4.3-presentation-port/u-screen-loader/TASK.md) | ✅ | 60m | E4.3.l | → codex |
| E4.3.w | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Status bar and frame-0 dispatch (07:E170, F0B4..F0CD)](tasks/E4-client/E4.3-presentation-port/w-status-bar/TASK.md) | ✅ | 60m | E4.3.d, E4.3.t | → claude |
| E4.3.x | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Sprite distortions in the presented match (CHR sprite banks, flicker)](tasks/E4-client/E4.3-presentation-port/x-sprite-distortions/TASK.md) | ✅ | 60m | E4.4.e | → claude |
| E4.3.y | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Scoreboard and field border of the score screen (01:B55C, 01:B955)](tasks/E4-client/E4.3-presentation-port/y-scoreboard/TASK.md) | ✅ | 30m | E4.3.x, E1.9.a | → claude |
| E4.4 | &nbsp;&nbsp;&nbsp;&nbsp;**[Godot client](tasks/E4-client/E4.4-godot/GROUP.md)** | ✅ |  |  |  |
| E4.4.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Godot project skeleton and ROM loading](tasks/E4-client/E4.4-godot/a-skeleton/TASK.md) | ✅ | 60m | E4.0 |  |
| E4.4.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Frame loop: 60.0988 Hz clock, logic step every $05E6 frames, frame on screen](tasks/E4-client/E4.4-godot/b-loop/TASK.md) | ✅ | 60m | E4.4.a | → claude |
| E4.4.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Pads: keyboard and 4 gamepads to the four NES pad bytes](tasks/E4-client/E4.4-godot/c-input/TASK.md) | ✅ | 60m | E4.4.b | → claude |
| E4.4.d | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Debug frame source: players, ball and camera drawn from RAM](tasks/E4-client/E4.4-godot/d-debug-view/TASK.md) | ✅ | 45m | E4.4.c | → claude |
| E4.4.e | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[NES palette (64 colours) and the PPU frame source](tasks/E4-client/E4.4-godot/e-palette/TASK.md) | ✅ | 45m | E4.3.n | → claude |
| E4.6 | &nbsp;&nbsp;&nbsp;&nbsp;**[Audio (APU synthesis and output)](tasks/E4-client/E4.6-audio/GROUP.md)** | ✅ |  |  |  |
| E4.6.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[APU synthesis I: project, frame counter, pulse channels](tasks/E4-client/E4.6-audio/a-apu-pulse/TASK.md) | ✅ | 60m |  | → claude |
| E4.6.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[APU synthesis II: triangle, noise, DMC and the mixer](tasks/E4-client/E4.6-audio/b-apu-rest/TASK.md) | ✅ | 60m | E4.6.a | → claude |
| E4.6.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Godot audio output: ApuSynth to an AudioStreamGenerator](tasks/E4-client/E4.6-audio/c-godot-output/TASK.md) | ✅ | 45m | E4.6.b, E4.4.d, E4.4.e | → claude |
| E4.7 | &nbsp;&nbsp;&nbsp;&nbsp;**[Client settings (video, audio, controls)](tasks/E4-client/E4.7-settings/GROUP.md)** | ✅ |  |  |  |
| E4.7.a | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Client settings model and storage](tasks/E4-client/E4.7-settings/a-model/TASK.md) | ✅ | 45m | E4.4.b | → claude |
| E4.7.b | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Apply video settings (window, scaling, aspect, filter, VSync, FPS, flicker)](tasks/E4-client/E4.7-settings/b-apply/TASK.md) | ✅ | 60m | E4.7.a, E4.4.e, E4.6.c | → claude |
| E4.7.c | &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;[Options screen (video, audio, controls)](tasks/E4-client/E4.7-settings/c-screen/TASK.md) | ✅ | 60m | E4.7.b, E4.4.c, E4.6.c, E8.d | → claude |
| E4.8 | &nbsp;&nbsp;&nbsp;&nbsp;[Play from power-on in the client (title, menus, match) and the two Core gaps it hit](tasks/E4-client/E4.8-play/TASK.md) | ✅ | 45m | E4.7.c, E3.6 | → claude |
| E4.9 | &nbsp;&nbsp;&nbsp;&nbsp;[Smooth real-time audio output (choppy sound, freeze when pausing repeatedly)](tasks/E4-client/E4.9-audio-smooth/TASK.md) | ✅ | 60m | E4.6.c, E4.8 | → claude |
| E4.10 | &nbsp;&nbsp;&nbsp;&nbsp;[Pad 3 Select freeze (07:CEA0) hangs Core forever; make it a multi-step freeze](tasks/E4-client/E4.10-pad3-freeze/TASK.md) | ✅ | 60m | E4.9 | → claude |
| E4.11 | &nbsp;&nbsp;&nbsp;&nbsp;[Sound requests' APU writes reach the synth (stuck notes on pause and screen changes); audio latency 40 ms](tasks/E4-client/E4.11-sound-requests/TASK.md) | ✅ | 60m | E4.9 | → claude |
| E4.12 | &nbsp;&nbsp;&nbsp;&nbsp;[Start during the attract demo stops Core (terrain pointer into PPU registers on screen 01/0A)](tasks/E4-client/E4.12-demo-start-terrain/TASK.md) | ✅ | 60m | E4.10, E4.11 | → claude |
| E40 | **[Stadium editor](tasks/E40-stadiums/GROUP.md)** | ✅ |  | E39 |  |
| E40.a | &nbsp;&nbsp;&nbsp;&nbsp;[Create and use stadium, field and stand designs](tasks/E40-stadiums/a-editor/TASK.md) | ✅ | 60m | E39.a | → codex |
| E40.b | &nbsp;&nbsp;&nbsp;&nbsp;[Place and resize team emblems, flags, banners and fan sections](tasks/E40-stadiums/b-objects/TASK.md) | ✅ | 45m | E40.a | → codex |
| E40.c | &nbsp;&nbsp;&nbsp;&nbsp;[Import PNG images as movable stadium objects](tasks/E40-stadiums/c-png/TASK.md) | ✅ | 30m | E40.b | → codex |
| E40.d | &nbsp;&nbsp;&nbsp;&nbsp;[Reuse imported pictures across stadiums](tasks/E40-stadiums/d-library/TASK.md) | ✅ | 35m | E40.c | → codex |
| E40.e | &nbsp;&nbsp;&nbsp;&nbsp;[Rotate stadium advertising text and images during matches](tasks/E40-stadiums/e-boards/TASK.md) | ✅ | 40m | E40.d | → codex |
| E41 | **[Content editor and match testing](tasks/E41-content-editor/GROUP.md)** | ✅ |  | E40 |  |
| E41.a | &nbsp;&nbsp;&nbsp;&nbsp;[Edit stand tiles, load local music and test matches from KunioEditor](tasks/E41-content-editor/a-workshop/TASK.md) | ✅ | 55m | E40.e | → codex |
| E41.b | &nbsp;&nbsp;&nbsp;&nbsp;[Animate stadium crowds and preview match reactions](tasks/E41-content-editor/b-crowd/TASK.md) | ✅ | 55m | E41.a | → codex |
| E41.c | &nbsp;&nbsp;&nbsp;&nbsp;[Animate flags and fabric banners and import fan PNG sheets](tasks/E41-content-editor/c-cloth/TASK.md) | ✅ | 45m | E41.b | → codex |
| E41.d | &nbsp;&nbsp;&nbsp;&nbsp;[Stadium object library, animated drums, smoke and goal confetti](tasks/E41-content-editor/d-supporters/TASK.md) | ✅ | 45m | E41.c | → codex |
| E41.e | &nbsp;&nbsp;&nbsp;&nbsp;[Stadium ambience and event-driven crowd audio](tasks/E41-content-editor/e-ambience/TASK.md) | ✅ | 55m | E41.d | → codex |
| E41.f | &nbsp;&nbsp;&nbsp;&nbsp;[Edit reusable stadium animations and manage layers](tasks/E41-content-editor/f-animation-layers/TASK.md) | ✅ | 60m | E41.e | → codex |
| E41.g | &nbsp;&nbsp;&nbsp;&nbsp;[Share complete custom stadiums in portable archives](tasks/E41-content-editor/g-stadium-archive/TASK.md) | ✅ | 55m | E41.f | → codex |
| E41.h | &nbsp;&nbsp;&nbsp;&nbsp;[Browse stadium thumbnails, animations and music with creator information](tasks/E41-content-editor/h-stadium-gallery/TASK.md) | ✅ | 55m | E41.g | → codex |
| E41.i | &nbsp;&nbsp;&nbsp;&nbsp;[Stabilize Windows exports and check the workshop increment](tasks/E41-content-editor/i-checkpoint/TASK.md) | ✅ | 55m | E41.h | → codex |
| E41.j | &nbsp;&nbsp;&nbsp;&nbsp;[Include the approved NSF collection in release archives](tasks/E41-content-editor/j-music-release/TASK.md) | ✅ | 30m | E41.i | → codex |
| E41.k | &nbsp;&nbsp;&nbsp;&nbsp;[Share stadium objects and animated groups through a live catalogue](tasks/E41-content-editor/k-object-catalogue/TASK.md) | ✅ | 55m | E41.j | → codex |
| E41.l | &nbsp;&nbsp;&nbsp;&nbsp;[Create catalogue controls only when the window opens](tasks/E41-content-editor/l-catalogue-lifetime/TASK.md) | ✅ | 10m | E41.k | → codex |
| E41.m | &nbsp;&nbsp;&nbsp;&nbsp;[Direct synchronized stadium layers with motion keys and event sequences](tasks/E41-content-editor/m-scene-timeline/TASK.md) | ✅ | 55m | E41.l | → codex |
| E41.n | &nbsp;&nbsp;&nbsp;&nbsp;[Select, copy and transform stadium pixels across frames](tasks/E41-content-editor/n-pixel-tools/TASK.md) | ✅ | 55m | E41.m | → codex |
| E5 | **[Netplay up to 12 players (dedicated Linux server and host in the client)](tasks/E5-netplay/GROUP.md)** | ✅ |  |  |  |
| E5.a | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay protocol and timing specification, split into leaves](tasks/E5-netplay/a-protocol-spec/TASK.md) | ✅ | 60m |  | → claude |
| E5.b | &nbsp;&nbsp;&nbsp;&nbsp;[Transport wrapper (LiteNetLib) and in-memory test transport](tasks/E5-netplay/b-transport/TASK.md) | ✅ | 60m | E5.a | → claude |
| E5.c | &nbsp;&nbsp;&nbsp;&nbsp;[Messages and binary serializer](tasks/E5-netplay/c-messages/TASK.md) | ✅ | 60m | E5.b | → claude |
| E5.d | &nbsp;&nbsp;&nbsp;&nbsp;[Handshake: HMAC challenge/response, mutual proof, rate limit](tasks/E5-netplay/d-auth/TASK.md) | ✅ | 45m | E5.c | → claude |
| E5.e | &nbsp;&nbsp;&nbsp;&nbsp;[Lobby state machine (slots, pads, ready, pack hash)](tasks/E5-netplay/e-lobby/TASK.md) | ✅ | 45m | E5.c | → claude |
| E5.f | &nbsp;&nbsp;&nbsp;&nbsp;[Server core: step clock, input arbiter, confirmed broadcast, hashes](tasks/E5-netplay/f-server-core/TASK.md) | ✅ | 60m | E5.d, E5.e | → claude |
| E5.g | &nbsp;&nbsp;&nbsp;&nbsp;[Client rollback core (prediction, rollback window, re-simulation)](tasks/E5-netplay/g-rollback/TASK.md) | ✅ | 60m | E5.c | → claude |
| E5.h | &nbsp;&nbsp;&nbsp;&nbsp;[Client clock sync, lead control and adaptive input delay](tasks/E5-netplay/h-timing/TASK.md) | ✅ | 45m | E5.g | → claude |
| E5.i | &nbsp;&nbsp;&nbsp;&nbsp;[End-to-end netplay simulation: 12 clients, latency and loss](tasks/E5-netplay/i-simulation/TASK.md) | ✅ | 60m | E5.f, E5.g, E5.h | → claude |
| E5.j | &nbsp;&nbsp;&nbsp;&nbsp;[Desync detection and resync](tasks/E5-netplay/j-resync/TASK.md) | ✅ | 45m | E5.i, E5.p | → claude |
| E5.k | &nbsp;&nbsp;&nbsp;&nbsp;[Leave, disconnect handling and reconnect](tasks/E5-netplay/k-reconnect/TASK.md) | ✅ | 60m | E5.j, E5.p | → claude |
| E5.l | &nbsp;&nbsp;&nbsp;&nbsp;[Dedicated server CLI, allowlist, Dockerfile and systemd unit](tasks/E5-netplay/l-dedicated/TASK.md) | ✅ | 60m | E5.f | → claude |
| E5.m | &nbsp;&nbsp;&nbsp;&nbsp;[Godot host and join screens, in-client host](tasks/E5-netplay/m-godot-netplay/TASK.md) | ✅ | 60m | E5.i, E5.k | → claude |
| E5.n | &nbsp;&nbsp;&nbsp;&nbsp;[Audio under rollback](tasks/E5-netplay/n-audio-rollback/TASK.md) | ✅ | 45m | E5.m, E4.6.c | → claude |
| E5.o | &nbsp;&nbsp;&nbsp;&nbsp;[Update NETPLAY.md for MatchConfig, rules, pauses, breaks, series and the 12-pad step](tasks/E5-netplay/o-spec-update/TASK.md) | ✅ | 60m | E6.a | → claude |
| E5.p | &nbsp;&nbsp;&nbsp;&nbsp;[Player health states and AI take-over](tasks/E5-netplay/p-health/TASK.md) | ✅ | 45m | E5.f | → claude |
| E5.q | &nbsp;&nbsp;&nbsp;&nbsp;[Break vote for absent players and the everybody-gone timer](tasks/E5-netplay/q-break-vote/TASK.md) | ✅ | 45m | E5.k | → claude |
| E5.r | &nbsp;&nbsp;&nbsp;&nbsp;[The network match plays under the room's view rule (wide screen in netplay)](tasks/E5-netplay/r-net-view-rule/TASK.md) | ✅ | 30m | E5.m | → claude |
| E5.s | &nbsp;&nbsp;&nbsp;&nbsp;[The host's match settings in the netplay room (mode, half time, bots, humidity, view, super shots)](tasks/E5-netplay/s-room-settings/TASK.md) | ✅ | 60m | E5.r, E24.c | → claude |
| E6 | **[12 human players (extended mode)](tasks/E6-twelve-players/GROUP.md)** | ✅ |  |  |  |
| E6.a | &nbsp;&nbsp;&nbsp;&nbsp;[Survey and design: one human per player](tasks/E6-twelve-players/a-control-design/TASK.md) | ✅ | 60m | E5.a |  |
| E6.b | &nbsp;&nbsp;&nbsp;&nbsp;[`HumanControl` state, snapshot and hash](tasks/E6-twelve-players/b-human-control/TASK.md) | ✅ | 60m | E6.a | → claude |
| E6.c | &nbsp;&nbsp;&nbsp;&nbsp;[12-pad step: the pad window for router, gestures, kickoff input, T358 press counters](tasks/E6-twelve-players/c-pad-window/TASK.md) | ✅ | 60m | E6.b | → claude |
| E6.d | &nbsp;&nbsp;&nbsp;&nbsp;[`MatchStarter` and setups: any line-up, `$0650` bits, resident captain slots](tasks/E6-twelve-players/d-starter/TASK.md) | ✅ | 60m | E6.c | → claude |
| E6.e | &nbsp;&nbsp;&nbsp;&nbsp;[Set pieces: a human taker is handed to the AI for the set piece](tasks/E6-twelve-players/e-set-pieces/TASK.md) | ✅ | 60m | E6.d | → claude |
| E6.f | &nbsp;&nbsp;&nbsp;&nbsp;[Penalties with humans on any position](tasks/E6-twelve-players/f-penalties/TASK.md) | ✅ | 60m | E6.d | → claude |
| E6.g | &nbsp;&nbsp;&nbsp;&nbsp;[Controller changes during a match as step commands](tasks/E6-twelve-players/g-commands/TASK.md) | ✅ | 60m | E6.d | → claude |
| E6.h | &nbsp;&nbsp;&nbsp;&nbsp;[Client: extended line-ups with local pads; markers for every human](tasks/E6-twelve-players/h-client/TASK.md) | ✅ | 60m | E6.d | → claude |
| E6.i | &nbsp;&nbsp;&nbsp;&nbsp;[Soak: 12-human matches to the end, determinism and snapshot round trips](tasks/E6-twelve-players/i-soak/TASK.md) | ✅ | 60m | E6.e, E6.f, E6.g | → claude |
| E7 | **[Content packs and mods: team editor, custom teams, supers, graphics](tasks/E7-content-mods/GROUP.md)** | ✅ |  |  |  |
| E7.a | &nbsp;&nbsp;&nbsp;&nbsp;[Content pack format specification](tasks/E7-content-mods/a-pack-format/TASK.md) | ✅ | 60m |  | → claude |
| E7.b | &nbsp;&nbsp;&nbsp;&nbsp;[Content pack loader and validator](tasks/E7-content-mods/b-pack-loader/TASK.md) | ✅ | 60m | E7.a, E8.b | → claude |
| E7.c | &nbsp;&nbsp;&nbsp;&nbsp;[Survey: every table indexed by the team id, the id's behaviour bits, per-side team record](tasks/E7-content-mods/c-team-data-survey/TASK.md) | ✅ | 60m | E8.a | → claude |
| E7.d | &nbsp;&nbsp;&nbsp;&nbsp;[Survey: supers as data (which ids and parameters a team may set, trajectory view for the editor)](tasks/E7-content-mods/d-shot-survey/TASK.md) | ✅ | 60m | E7.c | → claude |
| E7.e | &nbsp;&nbsp;&nbsp;&nbsp;[Survey and split: NSF music playback for packs](tasks/E7-content-mods/e-nsf/TASK.md) | ⏸ | 45m | E4.6.b |  |
| E7.f | &nbsp;&nbsp;&nbsp;&nbsp;[Survey and split: editable graphics (CHR ↔ indexed PNG, palettes)](tasks/E7-content-mods/f-graphics/TASK.md) | ✅ | 45m | E7.a |  |
| E7.g | &nbsp;&nbsp;&nbsp;&nbsp;[Template for custom team sprites, and the choice of sprite system for mods](tasks/E7-content-mods/g-sprite-template/TASK.md) | ✅ | 60m | E4.3.x, E7.f | → claude |
| E7.h | &nbsp;&nbsp;&nbsp;&nbsp;[Format: team, character and super files, team registry and hide list (CONTENT_PACKS.md §3.5/§3.6)](tasks/E7-content-mods/h-team-format/TASK.md) | ✅ | 60m | E7.c, E7.d | → claude |
| E7.i | &nbsp;&nbsp;&nbsp;&nbsp;[Core: per-side TeamRecord replaces the team-id table reads (classic teams byte-equal)](tasks/E7-content-mods/i-core-team-record/TASK.md) | ✅ | 60m | E7.c, E7.h | → claude |
| E7.j | &nbsp;&nbsp;&nbsp;&nbsp;[Loader and registry: team files, classic teams by stable id, team lists of every mode, hidden teams](tasks/E7-content-mods/j-team-loader/TASK.md) | ✅ | 60m | E7.h, E7.i | → claude |
| E7.k | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor exe (view): mods folder loading, team list and team sheet (behaviour, environment, characters, stats, supers)](tasks/E7-content-mods/k-editor-view/TASK.md) | ✅ | 90m | E7.o | → claude |
| E7.l | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor editing - new team from a template, save as a mod, hide and delete](tasks/E7-content-mods/l-editor-edit/TASK.md) | ✅ | 150m | E7.q | → claude |
| E7.m | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay: mod teams in the room and the match (registry numbers, Start, records on server and client)](tasks/E7-content-mods/m-net-teams/TASK.md) | ✅ | 60m | E7.j, E7.o | → claude |
| E7.n | &nbsp;&nbsp;&nbsp;&nbsp;[Core display and environment reads from TeamRecord (palettes, faces, screens, field set, music, weather)](tasks/E7-content-mods/n-core-display-reads/TASK.md) | ✅ | 60m | E7.i | → claude |
| E7.o | &nbsp;&nbsp;&nbsp;&nbsp;[Team select of the registry: mod teams offered and played locally, hidden teams setting](tasks/E7-content-mods/o-team-select-registry/TASK.md) | ✅ | 90m | E7.j | → claude |
| E7.q | &nbsp;&nbsp;&nbsp;&nbsp;[Super preview in the team editor (trajectory from Core) and descriptive names of the supers](tasks/E7-content-mods/q-super-preview/TASK.md) | ✅ | 90m | E7.k | → claude |
| E7.r | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor: characters' animations and states (T358 sprite records, the real renderer)](tasks/E7-content-mods/r-editor-animations/TASK.md) | ✅ | 90m | E7.k, E7.v | → claude |
| E7.s | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor - a save succeeds while another mod of the folder is broken](tasks/E7-content-mods/s-editor-reload/TASK.md) | ✅ | 20m | E7.l | → claude |
| E7.t | &nbsp;&nbsp;&nbsp;&nbsp;[Smoke TEAM EDITOR restores the whole session after the editor reloads content](tasks/E7-content-mods/t-smoke-session/TASK.md) | ✅ | 10m | E7.s | → claude |
| E7.u | &nbsp;&nbsp;&nbsp;&nbsp;[Team art: T358 heads, colours and emblem of a mod team (format, loader, renderer)](tasks/E7-content-mods/u-team-art/TASK.md) | ✅ | 60m | E7.f, E7.g | → claude |
| E7.v | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor: graphics tab (pixel tools on frames and tiles, colours, template export/import)](tasks/E7-content-mods/v-editor-graphics/TASK.md) | ✅ | 60m | E7.u | → claude |
| E7.w | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay: mod transfer server to client (mod list, missing files, cache, hash check)](tasks/E7-content-mods/w-net-transfer/TASK.md) | ✅ | 60m | E7.m | → claude |
| E7.x | &nbsp;&nbsp;&nbsp;&nbsp;[Netplay UI: mod teams in the network team select and screens; smoke with a new team](tasks/E7-content-mods/x-net-ui/TASK.md) | ✅ | 60m | E7.m, E7.w | → claude |
| E7.y | &nbsp;&nbsp;&nbsp;&nbsp;[Team editor - skills as named flags instead of a raw byte](tasks/E7-content-mods/y-editor-skill-flags/TASK.md) | ✅ | 45m | E7.l |  |
| E8 | **[Game data without the ROM at run time](tasks/E8-rom-free-data/GROUP.md)** | ✅ |  |  |  |
| E8.a | &nbsp;&nbsp;&nbsp;&nbsp;[Inventory of every ROM byte the game code reads](tasks/E8-rom-free-data/a-read-inventory/TASK.md) | ✅ | 60m |  | → claude |
| E8.b | &nbsp;&nbsp;&nbsp;&nbsp;[ClassicPrgRom built from byte ranges (no full ROM needed)](tasks/E8-rom-free-data/b-sparse-rom/TASK.md) | ✅ | 60m | E8.a | → claude |
| E8.c | &nbsp;&nbsp;&nbsp;&nbsp;[Pack builder tool: classic content pack from the developer's ROM](tasks/E8-rom-free-data/c-pack-builder/TASK.md) | ✅ | 60m | E8.b, E7.a, E7.b | → claude |
| E8.d | &nbsp;&nbsp;&nbsp;&nbsp;[Godot client starts from the content pack (ROM only as a developer option)](tasks/E8-rom-free-data/d-client-pack/TASK.md) | ✅ | 60m | E8.c, E7.b, E4.4.b, E4.7.a | → claude |
| E8.e | &nbsp;&nbsp;&nbsp;&nbsp;[DMC sample bytes in the classic pack](tasks/E8-classic-pack/e-dmc-samples/TASK.md) | ✅ | 45m | E4.6.c | → claude |
| E8.g | &nbsp;&nbsp;&nbsp;&nbsp;[The sparse-ROM stop (05:8DBB) and the endless locker room: no step after a match with rules is over](tasks/E8-rom-free-data/g-pack-gap-and-over/TASK.md) | ✅ | 120m | E8.b | → claude |
| E8.h | &nbsp;&nbsp;&nbsp;&nbsp;[The inventory generator keeps 05:8DBB (reads past a table's end)](tasks/E8-rom-free-data/h-inventory-read-past/TASK.md) | ✅ | 30m | E8.g | → claude |
| E9 | **[Typed match state over the RAM image](tasks/E9-typed-state/GROUP.md)** | ⏸ |  |  |  |
| E9.a | &nbsp;&nbsp;&nbsp;&nbsp;[Survey and design: typed state with a RAM adapter](tasks/E9-typed-state/a-design/TASK.md) | ⏸ | 60m |  |  |
