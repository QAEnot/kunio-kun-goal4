---
id: E29.j
title: "CLI: Kunio.Game.Server admin <command>"
status: done
estimate: 60m
depends: E29.i
scope: src/Game.Server/AdminCli.cs; src/Game.Server/Program.cs; tests/Game.Server.Tests/AdminCli*; tasks/E29-server-admin/j-admin-cli/
owner:
assignee: claude
needs:
---

# E29.j Admin CLI

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`Kunio.Game.Server admin [--port 7780] [--token-file admin-token.txt] [--config server.conf] [--json] <command> [args]` calls the
admin API on 127.0.0.1: `status`, `players`, `log [-f]`, `kick <id|name> [reason]`, `ban <ip|cidr|name> [--minutes n] [reason]`,
`unban`, `bans`, `host`, `captain`, `to-list`, `free-slot`, `settings key=value…`, `reset-draft`, `force-start`, `abort`,
`release-pause`, `end-break`, `lock|unlock`, `name`, `max-players`, `rotate-key`, `allow add|remove|list`, `say <text>`,
`shutdown [seconds]`, `restart [seconds]`.

## Context
For SSH sessions and scripts on the VDS. Port and token file default from `--config` (the same server.conf) so a plain
`admin status` works next to the server. Human output is short tables; `--json` prints the API's JSON.

## Read first
- `docs/ADMIN.md` §6; `Program.cs` (subcommands), `ProbeCommand.cs` (style of a client subcommand).

## Steps
1. Argument parsing and `--help`; exit codes 0 ok, 1 API error (message printed), 2 bad arguments, 3 server not reachable.
2. HTTP client calls; `log -f` follows the SSE stream.
3. Tests against a test host (from E29.e/f tests): status, kick, a refused action's exit code, bad arguments.

## Do not
- Never print the token.

## Verify
`python scripts/task.py test Game.Server.Tests "AdminCli"`.

## Done when
- [ ] Commands work; `NOTES.md` with an example session; committed with `E29.j: …`.
