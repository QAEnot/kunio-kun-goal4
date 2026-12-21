# E22.z Startup intro

- [x] RomPicker opens MainMenu directly for Minibattle. At first startup with intro data, the existing IntroView runs above the hidden, inactive title. It hands control back after the story without reloading the pack. SceneTransition follows the intro fades. The team editor and join redirects take precedence. Returning to Boot skips the intro.
- [x] FlowPilot checks Intro → Boot → MainMenu with a single intro, or Boot → MainMenu without intro data. The local settings, other modes, artwork, intro timing and controls are unchanged. Decision recorded in docs/DECISIONS.md.
- [x] Godot build clean. The -Shots run showed the logo, story, title, Game and setup in sequence (artifacts/E22z, files 00–04). The match reached Results and opened the archive. Game.Content.Tests TextTests and FontTests passed 14/14.
- [x] Separate headless launches with real key events passed both natural completion and skipping with Enter. Esc from setup returned to the title. Enter twice reopened setup without replaying the intro. These sandboxed runs logged a Windows certificate store warning and used no network.
- Created the new card and ran scripts/link_private.py in the isolated worktree because task.py start expects a card on main.
- No gameplay hypotheses or pending changes.
