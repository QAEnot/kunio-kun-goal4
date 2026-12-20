# E37.f

# Release review, 2026-12-20

## Evidence

- E37.1.a/b selected a local list of independent publishers and implemented opt-in P-256 signing in the build tool. E37.1.c and c.1 enforce trust for staging and installation, verify the client before launch, and check its actual entry in the standalone updater. Unknown or revoked publishers are refused. E37.1.d tested a future protocol, signed components, decline, spectator mode and a locally unknown publisher.
- The separate Windows release run used scripts/Test-UpdateRelease.ps1 and a disposable test key on loopback. 0.5.3 declined and watched, then accepted a synthetic 0.5.4. 49.3 MiB transferred in 13.0 s and 184.4 MiB reused. Checked 197 client, two editor and four Windows server files, installed, started, rejoined, and redirected from the root. This exercised the tree after E37.2.c. The temporary test version is not a public release. The fixture key was removed. Local test builds and screenshots are ignored under artifacts/security-e37-577f0f7/.
- E37.2.a/b selected and integrated a maintained DTLS implementation. E37.2.c checks direct UDP listen and dedicated hosts, denial of legacy negotiation, key changes, clients and bulk traffic. E37.2.d delivered all 64 reliable messages on each delayed loopback pair with controlled loss. See its NOTES for measurements and limitations.
- E37.b documents exactly what players, spectators, direct hosts and admin views see. Clipboard and Hello boundaries, non-ASCII, a long binary digit string, and invalid UTF-8 passed. No automatic peer address field was found in the tested rosters. IP privacy is subject to endpoint visibility and information users enter themselves.
- E37.c and c.1 retired name-based elevation, documented config migration and verified authenticated transfer, duplicate names and host departure. E37.d and f.1 covered old and multi-profile migration, forgetting, unavailable storage, and Windows DPAPI in-memory checks. No relay password persisted.
- E37.e and e.1 checked full role quotas, silent peer timeout, slot expiry, running match progress, limited auth history and admin queue saturation. No internet load test.
- Godot 4.7.2 .NET Windows smoke including -Netplay passed on the review tree with 88 matching hashes, 1760 audio comparisons and zero audio differences. Includes spectator, info-only, break, mod, draft and settings paths.

## Test totals

Full Windows Release suites on the review worktree with E37.f.1 included. The separate opt-in runs used the E34 local Windows loopback adaptation of Mednafen-Server 0.5.2 on port 4046, with no external server.

| Project | Initial passed | Skipped | Failed | Opt-in retry |
| --- | ---: | ---: | ---: | --- |
| Game.Update.Tests | 66 | 0 | 0 | ? |
| Game.Server.Tests | 41 | 1 | 0 | 2/2 MednafenHostTests including the skipped test |
| Game.Net.Tests | 353 | 3 | 4 | 9/9 MednafenTests including all three skipped tests |

464 of 468 distinct cases passed after retry. All four failures were previously recorded in E33.a and are tracked in [E33.b](../../E33-match-stats/b-baseline/TASK.md). They remain visible in the full suite. Focused security tests pass. No baseline assertions were suppressed or changed to mask these failures.

- MaxPlayersRejectsTheNextAuthAsFull expects rejection with spectator capacity left. The role assignment code intentionally falls back to watching. E37.e covers both outcomes.
- AnotherSimulationIsWelcomedFloorOnlyAndOfferedThePackagesOfItsPlatform uses protocol 9 for a future client. Protocol 9 is current. E37.1.d covers CurrentProtocol + 1.
- BotsBringTheBallToAGoalAndScore saw no goal within 2500 steps.
- AfterFiveMinutesTheSlotIsFreed failed at a log expectation after the session removal assertions. E37.e checks exact expiry and token disposal separately. Full reconnect scenario still requires triage.

## Remaining decisions and risks

| Priority | Owner | Recommendation |
| --- | --- | --- |
| High before distribution | Publisher and developer | Provision production signing keys outside the repository and distribute verified fingerprints independently. Test keys have no production trust. Protect private keys, define revocation communications and test rotation before deployment. |
| High before rollout | Server operator | Coordinate the direct DTLS cutover, use high-entropy room keys, migrate legacy admin configs, and keep the API off public interfaces. Shared keys authenticate room membership, not unique server identity. |
| Medium | Release QA | Exercise the Linux dedicated binary on Linux and direct play over representative WAN links. Windows packaging included Linux files but did not run Linux. Existing local measurements do not establish production capacity. |
| Medium | E33.b owner | Resolve the four baseline cases before claiming a clean full suite. |
| Medium | Player and operator | Check old profiles and backups after migration failures. Local-user compromise, manual execution of archives and deliberately entered public text remain outside these protections. |

See [the guide](../../../docs/SECURITY.md). No external distribution or release approval performed.
