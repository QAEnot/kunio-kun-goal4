# E30.m NOTES: client download request timeout and background finish

## Files
- `src/Game.Update/PackageDownloader.cs`:
  - Timeout: `RequestTimeout` = 5000 ms, `StallTimeout` = 30000 ms, `StalledError` = "the server stopped answering" (public consts);
    constructor `clock` (`Func<long>` ms, default `Environment.TickCount64`), `requestTimeout`, `stallTimeout` (optional parameters
    after `window`: source compatible with E30.h and E30.k callers). `Tick()` every frame. Each outstanding request keeps its send
    time (`Blob.Outstanding` is offset → ms). New public `Stalled`, `Resent`, `Duplicates`, `Busy`, `WorkerStep` (test hook).
  - Background: constructor `background` (default **false** = every step inline, exactly as E30.h; `UpdateFlow` passes true). The
    heavy steps go to one worker (a `Task.ContinueWith` chain on the thread pool, so strictly in order): the staged-manifest check
    in `Start`, a manifest's planning (`PlanManifest`: parse, hash staged files, copy from this download / local installs), each
    finished file (inflate to `*.raw`, size + SHA-256, place / copy to extra destinations), the copy for a destination added after
    its blob finished, and the final check (every file hashed again, then the `.complete-<component>` markers). The worker returns
    an `Action` that `Tick()` applies on the caller's thread (`TakePlan`: blobs, `Reused`, `Resumed`, log lines; `State = Staged`;
    `Fail`). `_have` / `_local` are the worker's only. `State` becomes `Staged` only after the final check was applied.
  - `Dispose` cancels (token checked per 80 KB buffer in inflate, copy, hash) and waits for the chain; a cancelled inflate deletes its
    `.raw`, a cancelled copy its `.copy`; parts stay. The final check uses a cancellable hash loop (same result as
    `PackageManifest.Verify`: missing / differing files) instead of `Verify`.
- `godot/Scripts/Net/UpdateFlow.cs`: the downloader with `background: true`; `Tick()` (downloader tick + settle) subscribed to
  `SceneTree.ProcessFrame` from Accept until the download ends or the flow is disposed; `FailureText(text)` (`net.update.stalled` for a
  stall, else `net.update.failed`); `GetLabel(text)` (`net.update.retry` after a stall, else `net.update.get`).
- `data/text/ru.json`, `en.json`: `net.update.stalled`, `net.update.retry` (the card said `update.stalled`; the 26 existing keys are
  `net.update.*`, so the same prefix).
- `tests/Game.Update.Tests/PackageDownloaderTests.cs`: the fake server has a clock, `Drop`, `Silent`, `Answer`, `Settle`, `RunTimed`;
  the old tests run in background mode (`Run` ticks until the worker is idle); 6 new tests.

## Confirmed (tests)
- A request the server drops is sent again once after 5 s and the download stages (`Resent` = 1, the request twice in the log).
- The late first answer after the re-sent one is ignored (`Duplicates` = 1, `Received` = the deflated total, counted once).
- A silent server: Failed at 30 s (+ ≤ one step) with "the server stopped answering", `Stalled`; probed with one request every 5 s
  (`Resent` ≤ 6), never the window again; the parts stay, nothing is marked complete. A new downloader resumes from the parts (no
  manifest request, `Resumed` > 0, less than half of the first run's bytes again) and stages.
- Every worker step runs on another thread than the caller; with one file's inflate blocked the caller went on delivering and ticking
  (slowest call < 2 s, the download stays Running and `Busy` until it is released), then staged.
- Dispose while the 3 MB exe is half inflated (`.raw` present): returns within 5 s, no `.raw`, no `.copy`, the exe not in
  `game/`, every file present is whole; the next downloader resumes and stages.
- E30.k's `UpdateSmokeTests` (inline mode, no `Tick`) still pass unchanged.

## Design notes / hypotheses
- **When a request counts as dropped.** The server (E30.g `UpdateTransfer`) serves each peer's requests in order and never drops them
  under its 128-request queue; LiteNetLib's reliable channel does not lose them. A plain "5 s unanswered → resend" would re-send the
  whole window whenever the server is slow (a listen server at 1/4 of 1 MB/s during a match, shared by up to 11 clients: one window
  of 256 KiB can take > 5 s), doubling the traffic and pushing the server queue past 128 (refused). So a request older than 5 s is
  re-sent only when the server already answered one sent later (it was skipped), or, while the server is silent for 5 s, the oldest
  one alone as a probe once per 5 s. Not measured against a real slow server.
- The stall counts only requests of unfinished files (past-the-end requests of a finished file do not hold the download), and the
  silence restarts whenever nothing is awaited (e.g. while the worker plans a manifest).
- Inline mode stays the default so E30.k's harness (which never calls `Tick`) keeps working; only the Godot client uses the worker.
- `Dispose` may still wait for a non-cancellable step: a manifest's `File.WriteAllBytes` (≤ 1 MiB), `File.Move`. The 109 MB exe's
  inflate and hashes are cancellable per 80 KB.
- Not tried in the Godot client against a real server of another version (as E30.h: needs a release with another game version);
  `SceneTree.ProcessFrame` ticking compiled, not run.

## Tests
- `python scripts/task.py test Game.Update.Tests "PackageDownloader"`: 15/15 (9 old + 6 new), 3 repeated runs green.
- `Game.Update.Tests "PackageDownloader|Updater|PackageManifest"` (the whole project): 53/53.
- `Game.Net.Tests "UpdateSmoke|UpdateTransfer"`: 12/12. `Game.Content.Tests "Text|Strings"`: 9/9.
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.

## Handoff
- **LobbyScreen (out of scope):** in `UpdateDialog`, show `u.FailureText(text)` instead of
  `text.Format("net.update.failed", u.Downloader?.Error ?? "")`, and use `u.GetLabel(text)` for the `get` action instead of
  `text["net.update.get"]`, so a stall reads «Сервер перестал отвечать…» with «Продолжить загрузку». Until then a stall shows
  «Загрузка не удалась: the server stopped answering» and «Скачать выбранное» (which already resumes from the parts).
- **docs/UPDATES.md §4 "Client side as built" (out of scope):** add the timeout rule (re-send after 5 s when a later request was
  answered, a probe while silent, Failed after 30 s of silence, parts kept) and the background worker.
- Optional: `NetSession.Tick` could call `Update?.Tick()` instead of the `ProcessFrame` subscription.
