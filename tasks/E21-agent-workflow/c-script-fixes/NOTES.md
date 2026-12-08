# E21.c notes

- `run` keeps stderr apart from stdout. E19.f's finish failed because a git CRLF warning about the developer's
  `godot/project.godot` (stderr) was read as conflicted file names; the merge was aborted cleanly.
- `run_tests` uses the console logger at normal verbosity: success prints one line from its summary
  ("total tests N, passed N, ..."); a failure prints each failed test with its error message (up to 3 lines) and the
  first `Kunio` stack line. Checked on a live pass (MatchConfig, 38), a filter without matches (exit 1) and a captured
  failure sample (E19.e's NotSupportedException).
- E19.f is merged by `finish` after this task (the check of the conflict path: TASKS.md only).
