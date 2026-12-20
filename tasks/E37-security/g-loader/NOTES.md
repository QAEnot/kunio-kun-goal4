# E37.g

## Result

- [x] BusyPanel and UiScreenView dim the finished menu picture and keep the game font, palette, spinning WaitingBall and moving chevrons. The existing scene loader still covers an early startup check before there is a content pack. No artificial minimum wait.
- [x] LobbyScreen follows the client's current stage even between Welcome and the first lobby snapshot. It shows creating, connecting, reconnecting, migrating or waiting for the room. A pending connection can be cancelled with Esc/B, the existing confirmation buttons or a click. Existing download progress, update decisions, team and break screens retain control. The match is unchanged.
- [x] VersionLauncher checks the same files on a worker when redirecting, starting an installed version from OptionsScreen or UpdateFlow, and starting the updater. Godot retains control of launch and quit. Closing the requesting view prevents a late launch. The separate updater still runs after the game exits.
- [x] English and Russian strings include a short connection failure hint. NetSmoke checks animation, dimming, cancellation and non-cancellable launch verification. E37.g.1 supplied the missing names for the isolated release fixtures after the first run stalled on the blank name.

## Verification

- TextTests 6/6, WaitingScreenTests 15/15, PublisherTrustTests and UpdaterTests 13/13. NetConfigsTests 8/8 in E37.g.1. Board check and git diff --check clean.
- Windows Godot netplay smoke with screenshots passed twice. On the integrated tree including E33.d and E37.g.1, the loader check passed, 107 state hashes matched and 2140 audio comparisons had zero differences. The sandbox could not open the Windows certificate store. Repeated with a normal Windows profile.
- The signed local release test passed with the changed 0.5.3 client and a synthetic 0.5.4 target. Decline and watch, download (49.2 MiB over loopback), staging, launch through the updater, join and root redirect all passed. Verified 197 client files, two editor files and four server files. No publication.
- Inspection of the timeout screenshot exposed a truncated diagnostic. After the release run was built, replaced it with a short localised hint. Two separate headless profiles using the final project returned from a closed loopback port to the join menu in five seconds. Inspected both languages. Screenshots remain local in artifacts/e37g-timeout/{ru,en}/ and artifacts/e37g-loader/.

## Limits

Local Windows verification only. The reconnect label shares the connection path and was exercised in the panel test. No manual WAN reconnect, DNS timing or physical controller test. Network and timeouts are unchanged.
