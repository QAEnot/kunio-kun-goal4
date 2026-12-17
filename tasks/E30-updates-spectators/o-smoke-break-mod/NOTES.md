# E30.o notes: netplay smoke of the held break, a room mod the client lacks, the Watch overlay

## Files
- `godot/Scripts/Net/NetSmoke.cs` (scope): the three new steps and their lines (below); the settings step now sets the shortest
  half (1 min: `settings=ok 1 min`, was 3 min) so that the match reaches the half break; `NetSession.SmokeSeconds` is
  `max(--smoke-seconds, MatchCap = 240 s)` and the smoke ends 120 frames after the break is over (it sets `SmokeSeconds` to 1e-9,
  NetMatchRunner finishes on its next frame). The match hook is the existing `NetSmoke.JoinSpectator()` call of NetMatchRunner
  (each frame from frame 120): the spectator joins on the first call, later calls run `MatchFrame`. The lobby hook is the existing
  `ShowWaiting` call.
- `scripts/Test-GodotClient.ps1` (scope): `-Netplay` runs `--smoke-netplay` with a fresh empty temp `--mods` folder (removed after)
  and requires the `KUNIO SMOKE NETPLAY hashes-equal` line; with `-Shots <dir>` it sets `KUNIO_SCREENSHOTS` only (no flow).
- `godot/Scripts/Net/NetMatchRunner.cs` (**outside scope, minimal bug fix**, see Confirmed 4): a captain's break readiness is latched
  for the rest of the break (`_breakReady`, reset when the break ends).

## The steps (as built)
1. **Held break** (`break=ok N`, N = frames of the break): match frame 180 → "four" (side 1, no captain) is removed from
   `NetSession.Extra`/`Pilots` and disposed without a Leave (LiteNetLib's Stop sends a disconnect; the server keeps the slot, health
   «отключён»). At the half break: the spectator "watcher" has no vote (`BreakWait.Votes` false) → its waiting screen
   (`NetWaiting.View` + `BreakWait.Info`, hidden over the match; NetMatchRunner's `BreakScreen.Wait`); the own captain "one" presses B/A
   on the runner's own break `NetLockerView` (В игру → `NetWishes` → EndBreak); being ready with somebody absent it gets the runner's
   vote screen (`RoomInfoView` + `BreakWait.Fill`): picture, A on «Играть без отсутствующих» (once), then its vote line is checked; then
   "two" (side 1's captain, its side waits for "four") sends EndBreak and BreakVote(go on) every 400 ms; the server ends the break,
   the session resumes and steps on. ok needs: absent seen by the own client, the watcher waits, picture taken with one side
   «one * / готов» and the other «two * / в раздевалке», the vote screen pictured and the own vote shown, steps after the resume.
2. **Room mod** (`mod=ok <bytes>`): with an empty `--mods` folder `UseModTeam` writes the smoke mod into it (only its `smoke/`
   subfolder is deleted at the end), so `NetSession.OwnMods` offers it. In the Room a NetClient "modless" (Watch role) joins with the
   base pack's gameplay hash and pack list (`ContentPack.LoadSet(pack)`), gets the ModList, downloads with `ModDownload` into a temp
   cache (one ModChunk taken every 4 lobby frames so the progress line shows), on its waiting screen (`NetWaiting.View(…, Kind.Mods)`,
   progress set from its own download: `NetWaiting.Fill` reads only `NetSession.Download`); then `ContentPack.LoadSet(pack, folders)`
   must give the room's hash, `UpdateGameplay` sends it; ok once the server's Players lists it with the Matches flag (the lobby), then it
   quits. Without a room mod the line is `mod=WRONG no ModList (… run with --mods <empty folder>)` and the run fails.
3. **Watch overlay** (`watch=ok <score> infos=N`): match frame 60 → "info" connects with its own `ClientHandshake` (simulation
   `--smoke-simulation n`, default `SimulationVersion.Current + 1`; NetClient has no simulation parameter, so this test-only path lives
   in NetSmoke only) → floor-only; from the first RoomInfo of the Match phase with a score the Watch overlay (a `WaitingView` filled as
   `LobbyScreen.FillWatch`: `InfoSpectator.Message/Info`, hidden over the match), after 30 frames a picture and the check (header «smoke:
   …», the score «a:b»), then a Leave.

## Confirmed
1. Real path (Godot headless, LiteNetLib loopback, classic pack, `Test-GodotClient.ps1 -Netplay -Shots`), two runs, both exit 0:
   `… settings=ok 1 min … spectator=ok 92 waiting=ok 34 break=ok 39 mod=ok 1651 watch=ok 0:0 infos=1` (checked=94, break held before
   step 1869) and `… spectator=ok 73 waiting=ok 49 break=ok 39 mod=ok 1651 watch=ok 0:0 infos=1` (checked=75, break at step 1481,
   121 s for the whole script). The rest of the line unchanged (kits, draft, fill, mod-team, own-super, spectator, waiting).
2. Pictures (looked at): `e30o-break.png` «Перерыв / 2й тайм», the message above the sprites, figures left and mirrored right, «ONE * /
   готов», «TWO * / в раздевалке», nothing overlaps. `e30o-break-vote.png` «Капитан ONE: готов», «Капитан TWO: в раздевалке», «Нет на
   месте: FOUR (отключён)», the rule, cursor on «Играть без отсутствующих», «Выйти из комнаты». `e30o-mod.png` «Загрузка модов комнаты»,
   figures, ball, «Загрузка 0.0 / 0.0 МБ» (771 of 1651 bytes at that frame). `e30o-watch.png` «SMOKE: матч», «Япония 1 0:0 BRAZIL»,
   «1й тайм 1:00», «Идёт матч», «ONE * / THREE», «TWO * / FOUR», footer «В списке 0, зрителей 2».
3. The smoke mod is 1651 bytes in 2 chunks; the downloaded set loads to the room's hash and the server places "modless" with it.
4. **Bug found and fixed (NetMatchRunner, minimal):** when the server ends a held break it clears the slots' Ready marks
   (`Lobby.BreakOpen = false` → `ClearReady`) one round trip before the client's session leaves the break, so a ready captain's
   screen went back to the break's locker room for those frames (log of run 1: "half break over" followed by a second "half break: the
   locker room before half 2"). Readiness is now latched per break (there is no way back from EndBreak); run 2 has no second locker
   room line.

## Hypotheses / not verified
- The own client's `LobbyScreen` Overlay.Watch / Overlay.Wait (Kind.Mods) paths are not run for the own client: the views are the
  same calls built for bots (as E30.l did for "three"); the own client stays the host captain.
- The break view of the watcher is built by the smoke as NetMatchRunner would for a spectator (its own runner does not run: an extra
  client has no picture).
- A drop by timeout (no disconnect packet) is not covered: LiteNetLib's Stop sends one, so the server learns at once.
- Timing: the break came after 1481-1869 steps (~75-95 s of match); `MatchCap` 240 s leaves room on a slow machine.

## Findings for others (not fixed, outside scope)
- **Watch overlay footer cut** in 4:3: «Комната на версии 0.1.1: вы её зритель.» (39 chars) is cut to «…0.1.1: вы» on a 256 px canvas
  (`WaitingScreen.DrawInfo` cuts by design, E30.j); it fits 16:9. A wrap or a shorter string would keep it.
- **Mod team name on the Watch overlay:** the listen server sets no `ServerOptions.TeamName`, so RoomInfo names a mod team by its
  look's classic English name («BRAZIL» for «Волки»); `NetSession.StartHost` (E30.q's file) could pass the registry's names.
- **Small downloads show «0.0 / 0.0 МБ»** (`WaitingLayout.Progress` in MB): KB below 1 MB would show progress.
- The Watch overlay has no figures (`new WaitingView()` without teams); RoomInfo field 11 (teams) could give them.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.
- `scripts/Test-GodotClient.ps1 -Netplay -Shots <scratch>`: 2 runs, exit 0, lines as above (the base smoke `KUNIO SMOKE OK` in the
  same runs). No unit tests added (Godot smoke only).

## Done when
- [x] The three steps pass and the screenshots were looked at.
- [x] `NOTES.md` written.
- [x] `status: done`, owner cleared, committed with `E30.o: …`.

## Handoff
- Run the netplay smoke with `scripts/Test-GodotClient.ps1 -Netplay [-Shots <dir>]` (a bare `--smoke-netplay` without an empty
  `--mods` folder now fails at `mod=WRONG …`). `task.py finish` runs only the base smoke, not the netplay one.
