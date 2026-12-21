# E22.x Sunset title

- [x] Installed the developer's chosen option 2 from the E22.w previews. The original 256×128 banner from local artifacts/E22w/variants/banners/2-sunset.png is now godot/Art/title.png. The existing Godot import, menu actions, fonts and layout are unchanged. Recorded the choice in docs/DECISIONS.md.
- [x] Godot headless smoke passed, including BOOT, with zero build warnings or errors. Checked the Russian and English captures in artifacts/E22x. The entire Russian screen PNG matched the selected preview byte for byte (SHA-256 056b62481374bed2f93612fbafdaa77d13f64d2ff85568b13af39fcedff6ca39).
- [x] Created the new card and claimed it directly in the task worktree with scripts/link_private.py because task.py start expects a card on the main branch. Only the original banner was added to the client. No pack screenshots or extracted artwork were committed.
- No open questions or follow-up changes.
