---
id: E30.m
title: "Client download: request timeout and background inflate"
status: done
estimate: 60m
depends: E30.h
scope: src/Game.Update/PackageDownloader.cs; godot/Scripts/Net/UpdateFlow.cs; tests/Game.Update.Tests/; data/text/; tasks/E30-updates-spectators/m-download-robustness/
owner:
needs:
---

# E30.m Client download: request timeout and background inflate

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A package download never waits forever: an unanswered chunk request is re-sent, and after repeated silence the download
fails with a readable error (the staged parts are kept for a resume). Finishing a file (inflate, SHA-256, copy or move into
staging) runs off the main thread, so the 109 MB exe no longer freezes a frame for about a second.

## Context
E30.h (`src/Game.Update/PackageDownloader.cs`, driven by `godot/Scripts/Net/UpdateFlow.cs`) keeps up to `Window` = 64
requests in flight and has no timeout: a request the server drops is never answered and the download stalls (E30.h NOTES.md,
open items). `Finish` of a blob calls `InflateTo` / `Inflate` / `Place` / `TryCopy` synchronously inside `OnChunk`, on the
Godot main thread. Out of scope: the listen server's eager deflate of its own install (`NetSession` → `OwnInstall.Store`),
which is a separate item.

## Read first
- `tasks/E30-updates-spectators/h-client-download/NOTES.md` (open items), `docs/UPDATES.md` §4 (transfer).
- `src/Game.Update/PackageDownloader.cs`: `Start`, `OnChunk`, the pump (`InFlight < _window`), `Finish`, `TakeManifest`,
  `InflateTo`, `Place`, `TryCopy`.
- `godot/Scripts/Net/UpdateFlow.cs`: how `Downloader` is created, fed and its `Progress` / `State` shown.
- `tests/Game.Update.Tests/PackageDownloaderTests.cs`: the fake server used by the tests.

## Steps
1. Timeout. Give `PackageDownloader` an injectable clock (`Func<long>` milliseconds, default `Environment.TickCount64`) and a
   `Tick()` that `UpdateFlow` calls every frame. Track the send time of each outstanding request; a request unanswered for
   `RequestTimeout` (5 s) is re-sent (counts in `Requests`); a duplicate or late chunk for an already-written range is ignored.
   With no chunk at all for `StallTimeout` (30 s), state becomes `Failed` with `Error` = "the server stopped answering";
   `.parts` stay for a resume. Constants public, overridable in the constructor for tests.
2. Background finish. Move the per-blob finish (inflate + hash + place/copy, and the manifest's `TakeManifest` planning) to a
   single worker (`Task.Run` chain or one `Channel`-fed loop), keep all downloader state mutations on the caller's thread:
   the worker returns a result that `Tick()` applies (new blobs to request, `_have`, failure). `State` becomes `Done` only
   when the last finish has been applied. `Dispose` waits for or cancels the worker and leaves no half-written file
   outside `.parts` / `*.raw`.
3. `UpdateFlow`: call `Tick()` each frame; show the stall error with a text key (`update.stalled` in `data/text/ru.json`,
   `en.json`) and offer "retry" (a new downloader resumes from the parts).
4. Tests in `PackageDownloaderTests`: `DroppedRequestIsResent`, `LateDuplicateChunkIsIgnored`, `SilentServerFailsAndKeepsParts`,
   `ResumeAfterStallCompletes`, `FinishRunsOffTheCallerThread` (the worker thread id differs; the caller is never blocked
   longer than a chunk write), `DisposeDuringFinishLeavesNoPartialFile`. Existing tests keep passing (drive `Tick()` where
   they wait for completion).

## Do not
- Do not edit files outside `scope:`; do not change the protocol (PackageRequest/PackageChunk) or the server.
- Do not touch the shared Game.Net harness files that E30.k uses.
- Do not run full suites.

## Verify
`python scripts/task.py test Game.Update.Tests "PackageDownloader"`; expected: all pass (39 old + the new ones).
Client build `godot/Kunio.Client.csproj`: 0 errors.

## Done when
- [x] A dropped request is re-sent, a silent server fails the download with a readable error, a retry resumes.
- [x] No inflate, hash or file copy on the main thread.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.m: …`.
