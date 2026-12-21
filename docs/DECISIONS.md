# Developer decisions (index)

One line per decision, newest topic last, with the file that holds the full text. Add a line whenever the developer
decides something (the coordinator does it in the task that records the decision). Russian quotes stay verbatim in
the linked file.

## Scope, distribution, platform
- 2026-11-18/19: native port, no ROM at run time; the classic pack is built locally from the developer's ROM and shared
  non-commercially; nothing from the ROM in git. Windows 10+, Godot 4.7.2 .NET (Compatibility), Linux .NET 8 server;
  Unity rejected. [EXECUTION_PLAN.md "Roadmap 2026-11"](EXECUTION_PLAN.md), [AGENTS.md](../AGENTS.md)
- 2026-11-25: milestone M1.5 (16:9, new UI and modes after the T358 hack, RU/EN, kits) before netplay M2; the original
  menus are replaced in the client, their Core code stays for ROM tests. [EXECUTION_PLAN.md](EXECUTION_PLAN.md)
- 2026-11-25: platform limits (flicker, 8 sprites a line, lag) are removed; the simulation does not change except the
  visibility rule. [EXECUTION_PLAN.md](EXECUTION_PLAN.md)
- T358 is used selectively: ask the developer about a mechanic first, read the hack only if they do not know.
- 2026-12-02: short test runs (filtered tests + Godot smoke); full suites only at milestones.

## View
- 2026-11-26: visibility is a match rule (`ClassicViewRule`), Wide = 416 px with all traits of visible objects;
  Classic stays ROM-equal. [research/notes/MODERN_VIEW.md](../research/notes/MODERN_VIEW.md), [E11](../tasks/E11-modern-view/GROUP.md)
- 2026-12-07: visual layout after T358 (sprites, screens). [E18](../tasks/E18-t358-screens/GROUP.md)
- 2026-12-07/08: Fill view, a third screen setting: fixed area 640x256 (a rule value, in the gameplay hash), integer
  scale k = largest with W/k >= 416 and H/k >= 234, fractional below 416x234, decorative frame past the cap.
  [E19](../tasks/E19-fill-view/GROUP.md), [E19.a NOTES](../tasks/E19-fill-view/a-design/NOTES.md)
- 2026-12-09: the fill view's decorative frame is made of the characters' sprites (built at run time from the pack).
  [E19.j](../tasks/E19-fill-view/j-sprite-frame/TASK.md)

## Game flow, modes, UI
- 2026-12-21: all game screens share the Minibattle setup background. [E22.aa](../tasks/E22-screen-polish/aa-background/NOTES.md)
- 2026-12-21: play the logo and monk story before the title. Minibattle opens local setup directly. [E22.z](../tasks/E22-screen-polish/z-startup-intro/NOTES.md)
- 2026-12-21: the Game screen has five items, Минибаттл / Классическая карьера / Сетевая игра / Статистика / Назад. [E22.y](../tasks/E22-screen-polish/y-game-menu/NOTES.md)
- 2026-12-21: use title artwork option 2, the six teammates watching the sunset. [E22.x](../tasks/E22-screen-polish/x-sunset/NOTES.md)
- 2026-12-21: the title screen has three items, Игра / Настройки / Выход. [E22.w](../tasks/E22-screen-polish/w-title/NOTES.md)
- 2026-12-21: use Misako with her hand extended beside the settings hints, as in the E22.u preview. [E22.v](../tasks/E22-screen-polish/v-misako/NOTES.md)
- 2026-12-21: settings show aspect ratio before window size. No render cap or sprite limit. Local and listen-server match reporting is on by default. HUD commentary has its own local switch, on by default. [E22.u](../tasks/E22-screen-polish/u-settings-review/NOTES.md)
- 2026-11-25: series pool (12 teams + Japan split into Japan 1/2), autoban, player stats on the lineup screen.
  [E13](../tasks/E13-game-flow/GROUP.md), [E14](../tasks/E14-new-ui/GROUP.md)
- 2026-12-01: half 120-600 s, overtime half 30-600 s; no win limit; used teams marked, not blocked; pause shows its
  owner and counts 4-3-2-1. [E13.a](../tasks/E13-game-flow/a-match-config/TASK.md), [E13.c](../tasks/E13-game-flow/c-series-autoban/TASK.md)
- 2026-12-02: font, music and player names come from the developer's T358 ROM into the local pack (not committed);
  half settings before every half as in T358. [E15.b](../tasks/E15-localization/b-font/TASK.md), [E14.h](../tasks/E14-new-ui/h-lineup-screen/TASK.md)
- 2026-12-08: penalties are shot by humans only; the AI takes set pieces as the original does for keepers.
  [E13.i](../tasks/E13-game-flow/i-penalties-humans-only/TASK.md)
- 2026-12-09: full-screen pictures (menus, intro, presentation, goal, victory) scale to the window height with square
  pixels; the side bars take the screen's background colour; no re-layout. [E22](../tasks/E22-screen-polish/GROUP.md)
- 2026-12-09: Ctrl+R returns to the first screen (the boot menu since E25.y) like the console's Reset; in netplay it leaves the room after a
  confirmation. Settings on Esc anywhere: an offline match pauses, a network match keeps running. Goal and victory
  screens as T358 draws them. [E22](../tasks/E22-screen-polish/GROUP.md)
- 2026-12-09: super shot rules are a general game setting "Original / Hack" (default Hack, T358's supers); passes unchanged;
  the classic game keeps the original's; in netplay the host's value. [E23](../tasks/E23-super-rules/GROUP.md)
- 2026-12-15: the bot levels are Normal / Medium / Hard ("Обычные / Средние / Крутые", formerly fast and turbo); Medium and Hard play as
  T358's bot speeds 1 and 2; Normal stays the original AI. [E28](../tasks/E28-bot-levels/GROUP.md)
- 2026-12-16: the game starts on the menu Играть / Сетевая игра / Настройки in every build; Играть: the intro (logo, the monk's
  story page), then the main menu; the T358 title screen is removed. [E25.y](../tasks/E25-review-fixes/y-boot-first/TASK.md)
- 2026-12-16: the menus always answer to fixed keys besides the bindings: arrows, Enter = Start, Space = A, Esc = B; F1 opens the
  settings anywhere, Esc only in the match (replaces "settings on Esc anywhere" of 2026-12-09 for the menus); a button is rebound by
  pressing the key on its row (Up/Down arrows move, so they come back by the reset); the controls' reset can be clicked by mouse.
  [E25.aa](../tasks/E25-review-fixes/aa-menu-keys-esc/TASK.md)
- 2026-12-15: keepers differ from field players: Medium keepers decide every step; Hard keepers also read the game's tables as the
  best keeper class and close the blind spots (near post, far corner, ball behind them) by own rules tuned by measurement; every
  keeper the AI plays. [E28](../tasks/E28-bot-levels/GROUP.md)
- 2026-12-16: (replaces the faster decisions and best-class tables, which measured worse) Medium/Hard keepers read a shot: stand at
  its crossing point and knock it away in the right frame (B: jump $54 / dive $3E, no power duel); a catch costs HP, so it is the
  extreme case and the catch rate sets the level (Medium catches while the duel is lost by at most 24, Hard never catches a powered
  ball); bots should read the game and change tactics by level (what to read: E28.e, open). [E28](../tasks/E28-bot-levels/GROUP.md)
- 2026-12-16: bots' tactics by level: neighbouring bots join the attack on a dangerous carrier; the nearer the match's end, the more
  active the bots; a team ahead drops back into defence, a team behind attacks regardless of positions (Medium partly, Hard fully,
  every player the AI plays). [E28.e](../tasks/E28-bot-levels/e-tactics/TASK.md)
- 2026-12-10: custom teams (team editor, E7): own behaviour and graphics on every screen, mirror matches later; playable in every
  new mode incl. the series (more than 12 opponents) and netplay, not in the classic 4:3 game (stays the original); stadium/weather/music/AI set are own fields defaulting to a classic
  group; supers, faces and poses per character for every team; new supers composed of phases deferred (pick existing ones first);
  mod teams deleted or hidden, classic teams only hidden; Godot/C# editor exe, no "team code". [E7](../tasks/E7-content-mods/GROUP.md)
- 2026-12-10: the new modes keep today's stadium and music (stadium row 0, weather from the room); a team's `stadium`/`music` are
  carried in its record but not used there. [E7.n](../tasks/E7-content-mods/n-core-display-reads/NOTES.md)
- 2026-12-15: team editor revision: new-team button over the list, roster sprites, a supers tab with an animated preview (kicker
  and ball) and export (PNG + JSON), a compact art template; **a new super is fully own** (phases with own values, own ball
  graphics), which lifts the 2026-12-10 deferral. [E27](../tasks/E27-editor-review/GROUP.md)
- 2026-12-15: custom super phases are built of the original subtypes' parts (speed, lift, gravity, aim offset, duration, strength,
  clamp) to compose any path; vanishing balls are a look of the timeline; colours beyond the NES palette; 6 phases; existing sounds
  allowed. [CONTENT_PACKS §3.6](CONTENT_PACKS.md)
- 2026-12-15/17: the presentation's vehicle (after the weather) crosses the whole window, drawn whole over the bars, entering with
  its front at the right edge; its speed is the original's on 4:3 and × width / 256 on a wider window; the ship × 6/5 more (ours) so
  that it reaches the left edge before the screen fades. [E25.f](../tasks/E25-review-fixes/f-vehicle-edge/NOTES.md),
  [E25.ac-af](../tasks/E25-review-fixes/af-vehicle-bars/NOTES.md)

## Players and netplay
- 2026-11-19: gameplay mods are allowed in netplay; clients compare gameplay hashes. [docs/NETPLAY.md](NETPLAY.md)
- 2026-12-08: netplay E5 starts now (after M1.5's E19/E20.a-d); all leaves for claude. [E5](../tasks/E5-netplay/GROUP.md)
- 2026-11-27: up to 12 humans; free and disconnected places are played by the AI; changes only in a pause or the
  half break. Server easy to deploy on any VDS. [docs/NETPLAY.md](NETPLAY.md), [research/notes/TWELVE_PLAYERS.md](../research/notes/TWELVE_PLAYERS.md)
- 2026-12-08: local play up to 4 pads; more humans only over the network. [E6](../tasks/E6-twelve-players/GROUP.md)
- 2026-12-08: kit colours: the captain's/host's choice is shared (everyone sees the same kits), chosen through pack/mod
  `kits/*.json` for now; deferred until E5. [E20](../tasks/E20-kit-colours/GROUP.md)
- 2026-12-08: kits per match: each side's captain chooses before the match (no change at half time); named variants
  (`"name"`) in kit files; similar shirts → the guest side takes its second kit or a darkened one. [E20.a NOTES](../tasks/E20-kit-colours/a-design/NOTES.md)
- 2026-12-09: replaces the automatic guest change above: on a kit clash the match does not start and the screen says
  plainly that a kit must be changed. [E20.g](../tasks/E20-kit-colours/g-clash-blocks-start/TASK.md)
- 2026-12-09: kits are chosen on team select: after the team, the field player (Left/Right shirt, Up/Down shorts), A, then the
  keeper the same way; colours from T358's kit table (16 shirts, 16 shorts); the choice is saved per team; an AI side gets a
  random kit that does not clash; the locker room's "Kit" menu gets "Shirt"/"Shorts" items (Left/Right); a clash shows a
  warning. [E20.h](../tasks/E20-kit-colours/h-kit-pick-model/TASK.md)
- 2026-12-09: netplay follows the local kit flow (team select dressing, locker room Kit menu, AI random non-clashing,
  start refused on a clash); the developer gives the server the T358 pack when needed. [E20.k](../tasks/E20-kit-colours/k-netplay-kit-picks/TASK.md)
- 2026-12-09: the lobby's Room phase is a captains' draft: common list of players in the middle, the two teams' positions on
  the sides; the first two players are captains (handover by cursor + confirmation); captains pick in turn (A on a name,
  A on an own position) until the list is empty or the positions are full, then rearrange or return players (a return
  gives that captain one extra pick); "Ready"
  confirms a line-up; "Reset" with both captains' agreement. E24.a answers: the keeper is drafted too (6 positions,
  up to 6 v 6), side 0's captain picks first, a handover to a list player swaps them, players left in the list are
  spectators. [E24](../tasks/E24-lobby-draft/GROUP.md), [NETPLAY §5](NETPLAY.md#5-lobby-menus-and-series)
- 2026-12-09: the lobby sends the list of players with their names (message 0x15 Players); a captain whose connection fails is
  replaced by the lowest-numbered human of the team still present. [E5.f NOTES](../tasks/E5-netplay/f-server-core/NOTES.md)
- 2026-12-16: server administration: a web panel built into the dedicated server plus a CLI over the same admin API; access only
  through an SSH tunnel (the admin port listens on loopback); one room per server for now; server notices to players (no chat);
  bans by IP and name kept across restarts; live config without rewriting server.conf. [E29](../tasks/E29-server-admin/GROUP.md)
- 2026-12-16: the server offers a client its own version (also an older one: versions side by side) and sends the package itself;
  everything is offered (game, team editor, server), the player picks what to update; a player who declines stays as a spectator
  (an info spectator for now, the format open for more); a spectator role, 16 by default, spectators may join the draft list when
  the versions match; waiting screen: the locker room figures left and mirrored right, a spinning ball in the middle as the loader,
  the text «Команды в раздевалках делают что то важное» centred above it; no package signing at this stage (the developer
  distributes the archives; a trust model without a single vendor is deferred), the package format keeps room for signatures; 2026-12-17: playing needs the same protocol, simulation version and content, the game version may differ (the update is offered, not required); the offer keeps every component ticked, the server's too, and shows the size that will really travel. [E30](../tasks/E30-updates-spectators/GROUP.md)
- 2026-12-17: the network screen keeps several named connection configs (Конфигурация №N / Новая конфигурация, Left/Right in a
  loop; save, delete); every typed field takes the clipboard (Ctrl+V, and an offer «Enter — вставить из буфера / Esc — ввести
  вручную» when typing starts); a local netplay debug mode: the player decides for everybody in the lobby, 1–11 bots are real
  clients with a simple pad AI, per-bot ping, jitter and loss (saved, editable in the lobby), names short + `_b`.
  [E31](../tasks/E31-net-menu/GROUP.md)
- 2026-12-09: player health: stalled 1 s / away 60 s without buttons / disconnected 5 s without packets → the AI plays, the player
  takes over again on return; a dropped player's slot is kept 5 minutes unless the captain (or its successor) puts another human
  there; quitting frees the slot at once; in a held break the team votes to wait for its absent players (majority, undecided =
  wait); if everybody is gone the match is kept 5 minutes, then ended. [docs/NETPLAY.md §10](NETPLAY.md)
- 2026-12-09: a player who is back (active again) while the AI plays their position waits; the others see "ready to join";
  any player may pause and the waiting player takes their position in that pause. A dropped player's name stays in the list,
  shown disabled. [docs/NETPLAY.md §10](NETPLAY.md)
- 2026-12-09: no time limit for a held half break: the players may wait as long as they need; the server keeps running.
  [docs/NETPLAY.md §6](NETPLAY.md)
- 2026-12-09: a resync because confirmations were lost (not a hash mismatch) does not count towards the 3-in-60-s desync
  limit; ResyncRequest carries the reason. [docs/NETPLAY.md §9](NETPLAY.md)

## Workflow
- 2026-12-08: token-economy flow: `scripts/task.py start/finish`, `tasks/NOW.md` read first, this file, short
  reports (about 15 lines) linking NOTES.md, related small leaves taken together. [E21](../tasks/E21-agent-workflow/GROUP.md)
- 2026-12-10: release archive: after a milestone or on request, one zip with the game and team editor (Windows), the dedicated
  server (Windows, Linux), the current classic pack and Russian instructions (`scripts/Build-Release.ps1`); the developer strips
  legally doubtful parts before sharing. [docs/BUILD.md](BUILD.md)
- 2026-12-18: character skills behave as in T358 (not the original); the shot from the ball needs no separate work after that;
  a simple document of all skills is wanted. [E32](../tasks/E32-t358-skills/GROUP.md)
- 2026-12-18: skill rules are a game setting "Original / Hack (T358)", default Hack, host's value in netplay (as E23).
  [E32](../tasks/E32-t358-skills/GROUP.md)
- 2026-12-18: input assist for the shot from the ball in Hack skills: A and B up to 4 frames apart are A+B (ROM: 2), an early
  follow-up A/B waits up to 8 frames for the lifted ball; Original stays ROM-exact. [E32.g](../tasks/E32-t358-skills/g-ball-shot-window/NOTES.md)
- 2026-12-18: the early follow-up after the lift waits for the whole lift ("A+B, then at once B" kicks the falling ball); Core matches
  the T358 machine step for step in the lift and the jump with the ball. [E32.h](../tasks/E32-t358-skills/h-ball-shot-fix/NOTES.md)
- 2026-12-18: Hack skills: on the ball (a holder on the ground, also just landed) a lone B shoots, A passes, A held with a direction
  is the pass-shot, all from the ball without A+B (the jump with the ball $30 + its follow-up); the A+B jump stays; Original
  unchanged. [E32.i](../tasks/E32-t358-skills/i-on-ball-shot/NOTES.md)
- 2026-12-18: Hack skills, standing on the ball (corrects E32.i): short hop with B for a foot shot, any direction
  with B for a header, tap A to pass or hold A to shoot a pass. Aim as on the ground.
  [E32.j](../tasks/E32-t358-skills/j-standing-on-ball/NOTES.md)
- 2026-12-20: Hack skills keep the running juggle. Its timer no longer cancels a human shot, pass or pass-shot.
  Opponents can still intervene. Original keeps the ROM timing. [E32.l](../tasks/E32-t358-skills/l-juggle-release/NOTES.md)
- 2026-12-20: Hack human knee input is a fresh A press with optional aim during an elbow strike or slide.
  Original and AI keep their previous triggers. [E32.m](../tasks/E32-t358-skills/m-knee-input/NOTES.md)
- 2026-12-20: Online, a human carrier's controls take priority over teammate calls from the first input with the ball.
  Pickup ends an active call. Applies to both skill settings. [E32.n](../tasks/E32-t358-skills/n-net-owner-input/NOTES.md)
- 2026-12-21: The developer confirmed permission to distribute the NSF collection. Include it in every full release ZIP after v0.7.0. [Release music](BUILD.md#release-music)
