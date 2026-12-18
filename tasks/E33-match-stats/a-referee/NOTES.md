# E33.a Match referee

## Delivered

- Game.Core MatchFact and optional observation buffer in ClassicMatch and ClassicStepState. Capture kick selection, accepted contacts, frame, goal, restart, foul and shootout setup decisions in their original order.
- Game.Net ServerOptions and ServerCore attach recording at Begin, consume only Confirm steps and stop it at finish, abandonment, shutdown or disposal. No changes to snapshots or hashes.
- Hello extension 4, value 1, opts in to reliable server-to-client ReportChunk (0x19) before the results lobby. Offsets and totals are bounded, ordered and reset per connection. Gzip JSON v1 review, 128 KiB compressed and 2 MiB expanded. No files sent or written by clients. Earlier builds ignore the extension and receive no new message.
- StatisticsScreen and StatisticsView present completed games from the local archive or current connection. Aggregate by logical team, drill into controller name/number, club, character and role. Journal details include the last touch and the end of the field for corners. Results use the recorded match ID so a disabled recorder cannot open yesterday's game.
- An accelerated tournament overflowed the original 64-snapshot channel. The writer now coalesces pending snapshots under a lock, retains checkpoint requests and bounds the separate journal backlog at 16,384 events.
- Game.Content Statistics contains the observer, versioned report and bounded background writer. Game.Server HostOptions and HostCommand add the referee directory. Godot NetSession and MatchRunner opt in for hosting or offline play. PpuFrameSource retains the offline recorder through half breaks. Client settings, menu, both translations and the options smoke include the toggle.
- scripts/obs/referee.py and overlay.html expose just the current report and the three browser views on loopback. export.py aggregates the selected series to CSV. See docs/REFEREE.ru.md for data conventions and usage.

## Evidence

- ClassicActionTransition.UpdateBallState (06:AB52) sets the possession bit. Time uses actual frame counts and StepClock units. Classic controllers follow $0568.., extended controllers use HumanControl, with Penalties.KeeperHuman for a stand-in. Read the low two bits of $0530+side (03:B12D). The high bits changed during an observed bot game. The role table is in research/notes/T358-LINEUP.md.
- At launch ClassicShot.ChooseSuper has the shot id. ClassicBallPass after T358Passes.AfterSetup distinguishes $85 from a pass before either the flat or airborne path can overwrite it. AD8B and the successful AF63 duel give the contact outcome, including $0F catch and $10/$17 deflections. The local tracker's test_saves_live.py also highlights deflections without a possession change.
- ClassicBallBounds.Goal decides the credited side. SetPieceSetup (01:BE88) saves the last touch in $068B and sets $04D6 to the taker. $44 is the touchline, $48 an end line. Keeper taker means goal kick. CornerGuard.Corner supplies the top/bottom split.
- For a foul, 06:9DFC requires a winning field player contact near the attacker's own end against a non-owner. The three $055B values come from the Y bands at 06:9E6D. They do not measure box membership. Per developer clarification use 03:B0AE's FieldBand on the victim, on copied RAM because the routine writes scratch bytes. Count the offender and log the victim. Shootout mode uses $57 bit 5, separately from the contact decision. Training never attaches a recorder.
- In the tournament fixture one kicker shot three times into a parry and then scored in the same attempt. Each reaction counts. Only a goal or the end of the attempt settles its outcome.

## Limits and follow-up

A successful defence is an estimate based on continuing the incoming motion on scratch RAM with the existing integrator, goal mouth from 06:BB89 and a 64-step horizon as in BotKeepers. Subsequent steering, special phases, friction, bounces and other players can change the outcome. Validate against annotated match recordings. No permanent account ID exists. Series aggregation uses names and match human numbers. For remote broadcasts the operator needs local access to the snapshot. No new public service or OBS binary plugin.

## Tests

- RefereeFactTests, RefereeHostTests and RefereeTests. BallShotStandingTests also checks the fact type for taps, held passes and shots. The bot match and tournament have identical state hashes with and without observation at every step. AdminSmokeTests drives two UDP clients against the real host, checks the archive after a kick and abort, then shuts down.
- Python unittest discovery in scripts/obs passed 2 tests. A local Chromium run against the bot match report verified roster, score and stats views, 12 active rows, dimensions, and no journal route. CSV check over two copies of the game plus an aborted and live game verified totals and filtering.
- Referee-specific results were 14/14 Core, 3/3 Net and 10/10 Server. The broader filtered checks included ClassicBallBoundsTests, ClassicPlayerContactTests, BallShotStandingTests, ServerCoreTests, ClassicNetMatchTests, AdminSmokeTests and AdminHostTests.
- Full suites in the worktree ran 1,311 tests. Core passed 770, skipped 9, failed 2. Net passed 320, failed 4. Content passed 169, failed 1. Server passed 36/36.
- The client built with no warnings. Test-GodotClient.ps1 -Flow passed the options check (including the toggle) and a full game through both locker rooms to Results, 2-7. The flow smoke intentionally skips writing to the user's real statistics folder. Recording itself was exercised by the server, replay and archive tests. OBS was tested through Chromium, not an installed OBS process.

## Results viewer and integration

- RefereeTests covers final, unfinished, damaged and locked files, round-trip network decoding and a two-game side swap. RefereeHostTests drives two players and a spectator through a three-part report. MessageCodecTests covers invalid chunks and round trips. Godot smoke walks archive, match, series, selection, comparison, journal and back to the parent.
- A concurrent Windows reader made MoveFileEx return access denied on current.json without delete sharing. Retry both transient Windows errors, coalesce intermediate updates and retain the independent journal. The repeated -Flow run with KUNIO_SCREENSHOTS wrote to the smoke folder, recorded both halves (7736 steps, 0-10), opened the right match via Select and survived 286 concurrent reads without a single unreadable snapshot.
- The 354 events and 14 participation rows in the completed flow were exported to CSV. Sums by team matched the final JSON for goals, assists, shots, successful defences and possession frames. Verified glyph coverage for the new labels separately in both languages.
- Integrated with E34.a/b. The server recognizes both Mednafen and referee options, and the listen host uses the same recorder factory over either transport. Real Mednafen runs require an external local relay.
- Test-GodotClient.ps1 -Netplay passed on the integrated branch. All 71 state checks agreed, 69 for the spectator, including the half-time wait and vote. This smoke tests normal networking, the separate host tests cover final report delivery.
- [x] Both server modes and offline recording, documented metrics, limits, player-facing results and OBS overlay.
- [x] Focused checks and handoff recorded. The developer requested a separate follow-up for the old failures (E33.b).
- [x] Use task.py finish to update ownership, board and status.

## Baseline failures

Reproduced all seven separately on the unchanged main checkout at ece6192. Kept the failing tests unchanged. The developer approved merging after focused tests and tracking these separately.

- Core T358BotLevelTests.EachLevelPlaysAMatch reaches unported far call $00. HumanCommandsTests.ASetPieceKeepsItsForcedAi gets no outfield restart.
- Net DedicatedOptionsTests.MaxPlayersRejectsTheNextAuthAsFull, UpdateTransferTests.AnotherSimulationIsWelcomedFloorOnlyAndOfferedThePackagesOfItsPlatform, PadBotTests.BotsBringTheBallToAGoalAndScore, ReconnectTests.AfterFiveMinutesTheSlotIsFreed.
- Content FontTests.T358FontWithTheBuiltInGlyphsCoversTheScreens finds a different set of uncovered characters.
