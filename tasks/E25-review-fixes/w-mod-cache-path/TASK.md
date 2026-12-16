---
id: E25.w
title: "Security: a server's mod version must not escape the net-mods cache folder"
status: todo
estimate: 30m
depends:
scope: src/Game.Net/Messages/ModMessages.cs; src/Game.Net/Mods/ModTransfer.cs; tests/Game.Net.Tests/Mods/; tests/Game.Net.Tests/Messages/; docs/NETPLAY.md; tasks/E25-review-fixes/w-mod-cache-path/
owner:
assignee: claude
needs:
---

# E25.w Mod cache path from the server's version string

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
A ModList from any server can only write files inside `<user data>/net-mods/`. Found on 2026-12-16 while reviewing mod safety for
E30: `ModOffer.Version` is checked only for length (`Wire.CheckString`, ≤ 32 UTF-8 bytes), and `ModDownload` builds the folder as
`Path.Combine(cacheDir, $"{Id}-{Version}-{12 hex}")`; a version such as `x/../../../../Desktop/a` puts the mod's files (names from
`ModFile.ValidPath`) in a folder outside the cache. The id and the file paths are already validated.

## Context
Files written are data with safe names and nothing runs them, but writing outside the cache must be impossible. A malicious or
broken server must not be able to do it.

## Read first
- `src/Game.Net/Messages/ModMessages.cs` (`ModFile.ValidPath`, `ModOffer`); `src/Game.Net/Mods/ModTransfer.cs` (`ModDownload`,
  `Folders`, `FilePath`); `tests/Game.Net.Tests/Mods/ModTransferTests.cs`; NETPLAY.md §5 "Mods".

## Steps
1. `ModOffer`: the version must be a plain segment (`^[0-9A-Za-z._+-]{1,32}$`, not `.`/`..`); a bad one fails decoding (the client
   rejects the ModList and plays its own content, as for other bad lists).
2. `ModDownload`: defence in depth: resolve every folder and file with `Path.GetFullPath` and require it to stay under the full
   cache path (+ separator); otherwise `Fail`.
3. Tests: versions with `/`, `\`, `..`, `:`, an absolute path; a valid list still downloads; NETPLAY.md §5 states the version rule.

## Do not
- Do not change the message layout or the protocol number (only validation).

## Verify
`python scripts/task.py test Game.Net.Tests "ModTransfer|ModMessages|Mods"`.

## Done when
- [ ] Bad versions refused, path check in place, tests pass; `NOTES.md`; committed with `E25.w: …`.
