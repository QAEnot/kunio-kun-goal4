# E21.a notes

## Files
- `scripts/task.py` (new): `start`, `test`, `finish`, `now`, `clean`.
- `tasks/NOW.md` (new): hand-written focus and open questions, generated tail (recent merges, in progress, ready,
  waiting on the developer).
- `docs/DECISIONS.md` (new): developer decisions by topic with links.
- `AGENTS.md`: "Session start"; `tasks/README.md`: the short path; `tasks/ASSIGNMENTS.md`: current split (the
  2026-11-19 table and the old message to codex removed; they stay in git history).

## Confirmed
- `task.py test Game.Core.Tests "MatchConfig"`: one line, 38 passed. A filter matching nothing fails (exit 1).
  dotnet output is localised on this machine: the script sets `DOTNET_CLI_UI_LANGUAGE=en`.
- `task.py start E19.e`: worktree, 2 linked file sets, card claimed with CRLF kept (2 changed lines); then removed by
  hand (E19.e not started).
- `task.py clean`: nothing left after the manual cleanup of 2026-12-08.
- `finish` was run on this task itself (`--no-tests --no-client`, docs and a script only).

## Hypotheses / follow-ups
- `finish` with `--test` and the client rebuild path is exercised first on the next code task (E19.e/f).
- `git worktree remove` may still leave an empty folder (Permission denied while VS Code holds it); `finish` and
  `clean` delete such folders only when they hold no files.
