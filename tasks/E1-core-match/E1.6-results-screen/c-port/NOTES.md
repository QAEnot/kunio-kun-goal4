# E1.6.c notes

Files: `src/Game.Core/Screens/Results/ClassicResultsScreen.cs` (far $2F = 02:BB5D, all 11 sub-screens),
`src/Game.Core/Sound/ClassicNmi.cs` (NMIs inside a step run the sound driver; disabled when the host
runs no frames, i.e. in recorded replays), `ClassicMatchStep` routes screen 3 (C26C) to Core,
`ClassicHalfTimeMenu.FadeOutToEnd` runs one driver frame per fade step, `ClassicVictoryMotion.Handle`
internal; tests `tests/.../Screens/Results/ClassicResultsScreenTests.cs`, acceptance test extended.

Confirmed:
- ROM differential, 6000 random states over the 11 sub-screens: 5266 compared (each sub-screen 226..587);
  skipped 257 NMI waits (D062, AE3D, D187), 177 unmodelled reads, 300 original hangs (Core refuses those too).
- Replay of the recorded end of a match (b5-end-leave, entering 3/0 and 3/1) matches 49/49 steps.
- Headless: seeds 12345/1/42 play the whole match and the whole results screen to its idle sub-screen $0A
  (e.g. results at step 8711, sub-screen 1 waits ~160 steps for the music — $07E5 bit 1 from the ported
  driver — finished at 11999). Regular test `DefaultSeedsReachTheResultsScreen` checks 9 such runs.

Sub-screens (hypothesis: ending sequence after the final): 0 set-up (BA66 figures, sound $0B),
1 victory figures until the music stops then sound $44, 2 text screen $1C (02:BCD0 by $061F),
3 up to seven picture screens $1E.. (02:BEEC records with sprites), 4 screen $24, 5/6 timed pages (sound $4C),
7 text writer (text $061F + $36), 8/9 closing scene on screen 0 (02:AE01 timeline, palette steps 02:AB40,
D036 full brightness), 10 idle. AE7C = 16-bit countdown $0589/$058A, paused while pad 1 holds Start/Select.
