# E25.ag Online match review

## Confirmed
- The foul gate in 06:9DFC selects one of three Y bands (06:9E6D). All three formations in 00:BDE8 have a wall. The recorder already distinguished the penalty area with 03:B0D7, but only with a facts sink. MatchFact.Foul now returns that decision even on peers without an observer.
- ClassicPlayerContact stores a fourth restart selector in $055B for online fouls inside the offender's box. ClassicFieldEvents and ClassicMatchStep agree on both announcements. ClassicKickoffSetup uses the ordinary formation for the other players and the kicker, keeper and ball rows of the supplied 00:BDFA shootout formation, mirrored for the left goal. The single penalty follows the match restart timer and release at 07:C87B. It never sets the shootout flag, replaces the clock or advances the shootout.
- The new rule in MatchRules.ForNetplay and the choice of the first human in formation order (keeper last, position zero on CPU sides) are project decisions for this fix. The original modes keep their formations. SimulationVersion is 12. Clients and server need the same simulation.
- ClassicPresentation, ModernView and FieldNumbers use the HUD's player mapping, 3 by 5 digits and a one-pixel outline in both online control layouts. Hud.Banners and Hud.Commentator show the restart with the actual kicker.
- During TeamSelect, LobbyState.Config still contains the previous sides. NetWaiting used them, and NetTeamSelectView could mistake a previous mod id for an acknowledged pick. Both use LobbyState.SelectedTeam now. LobbyScreen keeps the waiting screen and updates each selected side in place. NetLockerView and LockerRoomScreen follow fresh lobby snapshots after kit or lineup changes.

## Verification
- [x] Game.Core.Tests 58/58 including the original contact comparison, both goals, boundary fouls, AI, field and keeper takers, restored state with and without an observer, normal play, shootouts and the golden hash.
- [x] Game.Presentation.Tests 28/28 including FieldNumbersTests, MatchBannerTests and CommentaryTests. Inspected the rendered penalty with the local classic pack.
- [x] Game.Net.Tests 47/47 including LobbyTests with exchanged teams, either host side, unrelated picks and a repeated mod pick.
- [x] Godot headless netplay smoke with screenshots passed. 97 matching hash samples, 275 rollbacks, waiting and break checks passed. This run preceded the final keeper-only and whistle refinements, covered by the focused tests.
- [x] Task board check and git diff --check passed.

## Limits
No wrong final team in the captain's configuration reproduced. The stale waiting pictures and stale kit/lineup display are separate from a wrong match team. No remote server deployed. Local preview files are under artifacts/E25.ag outside Git.
