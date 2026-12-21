# E22.y Game menu

## Result

- [x] BootMenuScreen shows the requested five rows in both builds. The first uses menu.minibattle and keeps the existing local intro and match setup. No changes to the match modes or simulation.
- [x] The normal page uses the title selection band. The compact view still reports missing data, errors and skipped mods. Select (Shift by default) opens developer tools in debug builds. B or Back returns one level. These presentation and shortcut choices were made during implementation.
- [x] Updated the RU/EN text tables and docs/DECISIONS.md. RomPicker.BootSmoke checks the list order, cursor and mouse targets, disabled actions, debug tools, return and fallback glyph coverage.

## Verification

- [x] The additional Godot -Flow run reached Results after both halves (0–6), cleared the transitions and opened the match archive.

- [x] TextTests and FontTests passed 14/14. Godot built with no warnings or errors. The boot, career and statistics smoke checks passed. The sandbox blocked access to the Windows certificate store on the first attempt. The standard script ran successfully outside the sandbox.
- [x] Inspected the RU/EN Game screens, missing data and developer tools under artifacts/E22y. The Russian title capture matched E22.x byte for byte. No screenshots or pack data in git.
- Created the card in the isolated worktree and ran scripts/link_private.py because task.py start expects an existing card on main.
- No gameplay hypotheses. Suggested follow-up is a visual review of the local setup screen after Minibattle.
