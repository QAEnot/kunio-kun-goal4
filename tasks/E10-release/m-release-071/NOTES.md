# E10.m Release v0.7.1

## Changes and evidence
The developer requested a published patch release. The remote default branch and v0.7.0 both pointed to 981d253. The new card was claimed in a separate worktree with private fixtures linked manually, as the card did not exist on the integration branch.

The candidate at ac9774e already uses protocol 13 for the shared squad and simulation 12 for online penalties. Updated Hello.CurrentGameVersion, CHANGELOG.md, deploy/release/README.ru.txt, docs/NETPLAY.md and docs/UPDATES.md. No changes to wire formats, simulation or content. No new gameplay hypotheses.

## Verification
293 Release tests passed with no skips. Game.Net 68 (handshake, frozen floor, co-op and lobby), Game.Core 29 (version, penalties and career), Game.Presentation 64 (commentary, numbers, stadium and banners), Game.Content 63 (stadium and music), Game.Server 3 (update release) and Game.Update 66.

## Publication
Build from the final merge so the tag and BUILD-INFO agree. Check the Godot smoke, clean extraction, music, four manifests and hosted SHA-256 after integration. Keep the ZIP, QA files and local content outside Git. No live server deployment.
