---
id: E5.c
title: Messages and binary serializer
status: done
estimate: 60m
depends: E5.b
scope: src/Game.Net/Messages/; src/Game.Net/Game.Net.csproj; tests/Game.Net.Tests/Messages/; tests/Game.Net.Tests/Game.Net.Tests.csproj; docs/NETPLAY.md; tasks/E5-netplay/c-messages/
owner:
assignee: claude
needs: rom
---

# E5.c Messages and binary serializer

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
Every message of NETPLAY.md §3 is a C# record with `Write(Span<byte>)`/`Read(ReadOnlySpan<byte>)` exactly in the documented layout, with round-trip and size tests.

## Context
The table in NETPLAY.md §3 is the contract; later leaves only use these records.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §3

## Steps
1. `src/Game.Net/Messages/MessageType.cs` (byte enum with the §3 type codes), one record per message (`Hello`, `Challenge`, `Auth`, `Welcome`, `Reject`, `LobbyState`, `LobbyRequest`, `PeerInfo`, `Start`, `Input`, `Confirmed`, `Ping`, `ResyncRequest`, `State`, `Leave`, `Reconnect`).
2. `MessageCodec.cs`: `static int Write(IMessage m, Span<byte> buffer)` and `static IMessage Read(ReadOnlySpan<byte> data)`; little-endian (`BinaryPrimitives`); strings U8 length + UTF-8, max 32 bytes (longer → `ArgumentException`); `State` RAM deflate-compressed (`System.IO.Compression.DeflateStream`).
3. Reject malformed input with `FormatException` (truncated, unknown type, count out of range: Input 1..16, Confirmed 1..8).
4. Tests: `EveryMessageRoundTrips` (random field values, 1000 each), `SizesMatchTheSpec` (each fixed-size message's byte count equals §3), `MalformedIsRejected` (every prefix of a valid message throws), `StateCompresses` (a real 2 KiB RAM from a capture is ≤ 1200 bytes, if the ROM is available; skippable).

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).
- Do not change the layout: if §3 is wrong, fix `docs/NETPLAY.md` in the same commit and say so in NOTES.md.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Messages"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all message tests pass.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E5.c: <summary>`.
