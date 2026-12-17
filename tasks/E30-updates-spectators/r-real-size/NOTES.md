# E30.r notes

## Files
- `src/Game.Update/DownloadEstimate.cs` (new): fetches the offered manifests only, plans what is missing, `Sizes(chosen)` per package.
- `src/Game.Update/PackageDownloader.cs`: `Progress` counts deflated bytes as they travel (was raw), the dialog's measure.
- `godot/Scripts/Net/UpdateFlow.cs`, `LobbyScreen.cs` (`UpdateDialog`): total for the ticks and each component's share; no sizes
  until the manifests are here. `UpdateReleaseSmoke.cs`: logs the estimate.
- `data/text/ru.json`, `en.json`: `net.update.travels`, `net.update.measuring`. `docs/UPDATES.md` §4.

## Confirmed (`scripts/Test-UpdateRelease.ps1`, 0.1.1 -> 0.1.2, UDP on localhost, one machine)
| | bytes |
|---|---|
| whole packages (the old dialog) | 160,056,682 |
| estimate in the dialog | 47,307,645 (game 4,878,452; editor 0; server 42,429,193) |
| really received | 48,674,972 |

- The estimate is 2.8 % low. It was ready 191 and 282 ms after the estimate was started (two runs).
- The dialog showed «около 45.1 МБ», the loader 46.4 as the total: the loader replaces expected lengths by real ones.
- The server exe is about 90 % of the download: with the server unticked the same update would be about 4.7 MB.

## Hypotheses
- The 2.8 % comes from using one deflate ratio per package (exe files compress worse than the average). Not measured per file.

## Deviations from the card
- The plan runs on the main thread: it compares manifests and file lengths only, no hashing. A file damaged on disk with its length
  intact is therefore counted as present; the download still checks the hash and fetches it.
- While the estimate is not ready the dialog shows «Считаю…» and no sizes, not the package size (it would jump from 152.7 to 45 MB).
- «около» instead of «≈».

## Tests
- `Game.Update.Tests` "Download": 17/17 (two new: shared and present files; resumed parts and a wrong manifest).
- `Game.Net.Tests` "UpdateSmoke|UpdateTransfer": 14/14. `Game.Content.Tests` "Text|Strings": 9/9.
- `Test-UpdateRelease.ps1`: `UPDATE RELEASE ok`, 46.4 MiB in 17.0 s (2.72 MiB/s). Client build 0 warnings, 0 errors.

## Handoff
- E30.s: the speed stays far below the 4 MB/s limit (2.72 MiB/s average, about 3.2 MiB/s at its steadiest).
- Not part of this card: `UpdateDialog` reads all installed manifests every frame through `IsPresent`; could be cached.
- A component whose files all come from another one shows «0.0 МБ» (the editor here).
