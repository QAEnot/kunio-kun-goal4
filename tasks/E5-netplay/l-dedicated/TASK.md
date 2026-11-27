---
id: E5.l
title: Dedicated server CLI, allowlist, Dockerfile and systemd unit
status: deferred
estimate: 60m
depends: E5.f
scope: src/Game.Server/; deploy/; tasks/E5-netplay/l-dedicated/
owner:
assignee:
needs:
---

# E5.l Dedicated server CLI, allowlist, Dockerfile and systemd unit

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2: deferred until M1 is done (the coordinator sets `status: todo` and `assignee:` then).

## Goal
`Kunio.Game.Server host ...` (NETPLAY.md §10) runs `ServerCore` on LiteNetLib with a key file, an IP/CIDR allowlist reloaded on SIGHUP, a content pack, and ships as a Docker image and a systemd unit.

## Context
Developer's decision (2026-11-27): no fixed server location; the server must be easy to deploy on any VDS or other hosting: a self-contained single-file build (linux-x64, win-x64) and a Docker image, one config file, a short step-by-step deploy guide, sane defaults (ports, pack path), modest RAM/CPU.

The Linux dedicated server of the plan. The existing `replay` command stays.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §10; `src/Game.Server/Program.cs`; `docs/CONTENT_PACKS.md` §4

## Steps
1. Command line parsing for `host` (`--port`, `--key-file`, `--allow`, `--max-players`, `--pack`, `--mods`, `--admin`, `--log`); clear errors and exit codes.
2. `Allowlist.cs`: IPv4/IPv6/CIDR lines, `#` comments; reload on SIGHUP (`PosixSignalRegistration`).
3. `deploy/Dockerfile` (multi-stage, `mcr.microsoft.com/dotnet/runtime:8.0`, pack mounted as a volume, never baked in), `deploy/kunio-server.service`, `deploy/README.md`.
4. Tests in `tests/Game.Net.Tests` are not in this scope: add `src/Game.Server` unit tests only if a test project for it exists; otherwise verify by the commands below and write the output in NOTES.md.

## Do not
- Do not bake a content pack or ROM into the image.
- Do not log room keys.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the solution passes; `dotnet run --project src/Game.Server -- host --help` prints the usage; a local run accepts a loopback client from E5.i's helper (describe in NOTES.md).

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.l: <summary>`.
