---
id: E5.d
title: Handshake: HMAC challenge/response, mutual proof, rate limit
status: done
estimate: 45m
depends: E5.c
scope: src/Game.Net/Auth/; src/Game.Net/Transport/; tests/Game.Net.Tests/Auth/; tests/Game.Net.Tests/Transport/LiteNetTransportTests.cs; docs/NETPLAY.md; tasks/E5-netplay/d-auth/
owner:
assignee: claude
needs:
---

# E5.d Handshake: HMAC challenge/response, mutual proof, rate limit

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
`Handshake` implements NETPLAY.md §4 on both sides (server and client state machines) over `ITransport`, without ever sending the key.

## Context
Used by the server core (E5.f) and the client (E5.g/E5.m).

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §4

## Steps
1. `RoomKey.cs`: key bytes = SHA-256(UTF-8(text)).
2. `ServerHandshake.cs` / `ClientHandshake.cs`: states Hello → Challenge → Auth → Welcome; proofs as in §4 with the exact domain strings `KNNP1-C` and `KNNP1-S`; constant-time comparison (`CryptographicOperations.FixedTimeEquals`); 5 s timeout; 3 bad proofs per IP per minute then `Reject(BadKey)` without checking.
3. Tests over `MemoryTransport`: `RightKeyIsWelcomed`, `WrongKeyIsRejected`, `KeyBytesNeverOnTheWire` (scan every sent packet for the key and its SHA-256), `FakeServerIsDetected` (server without the key: client fails on the server proof), `RateLimit`, `TimeoutDrops`.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).
- Do not use LiteNetLib's connection key.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Auth"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all auth tests pass.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E5.d: <summary>`.
