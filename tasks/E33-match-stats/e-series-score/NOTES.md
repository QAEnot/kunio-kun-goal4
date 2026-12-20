# E33.e Series score

## Confirmed

- Hud.Clock still had both rows. E33.d's restart fixture passed no series, so its free kicks and tournament showed only the game score. NetMatchRunner also left SeriesWins unset even though the server includes the series in Start. Offline MatchRunner set the row for Minibattle only.
- TeamSelectScreen displays series wins and MatchRunner.Finish and Lobby.FinishMatch record the winner. Hud.SetSeries now maps these wins into RAM score order (host first) for both runners, including a penalty tournament. The network source is LastStart.Series, also available to spectators. Training and an absent series have no row. The displayed series stays fixed while goals change. No change to rules or protocol.
- HudTests checks both orders, a 0-0 series, both views, and hiding the line. CommentaryTests supplies 2-1 to the restart pictures. Local examples in artifacts/E33e/HUD.pdf include four kicks with test pad input. At the fifth setup both views showed 0-2 in the game and 2-1 in the series. Temporary capture code was removed. Waiting for the setup phase alone missed the lit frame, so the capture used the full ten-second clock on the next kick.

## Checks

- RestartPictures with four extra kicks in both views passed (2/2). No ROM or pictures in git.
- HudTests and CommentaryTests passed (26/26). Godot netplay smoke passed with 116 matching checks, 114 spectator checks and 300 rollbacks. No audio differences.
- Follow-up coverage could play two consecutive games in the network smoke and check the second Start score. This smoke played one game. The nonzero score was verified in the renderer.
