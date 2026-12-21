---
id: E36.g
title: Verify the numbered career round translations
status: todo
estimate: 15m
depends: E36.f
scope: godot/Scripts/Net/LobbyScreen.cs; godot/Scripts/Ui/Screens/DraftScreen.cs; tests/Game.Content.Tests/TextTests.cs; tasks/E36-career/g-round-text/
owner:
assignee: codex
needs:
---

## Goal
Use the existing numbered text pattern on both shared career screens and verify all four round IDs.
## Context
The developer requested resolution of the E36.e localization failure found during E41.k.
## Read first
E36 GROUP.md, TextTests and the two career screen lookups.
## Steps
1. Check both tables and use the same key construction as other numbered families.
2. Keep the literal scan and verify all four round names.
## Do not
Change translations, gameplay, network formats or weaken the text scan.
## Verify
Run Game.Content.Tests and Godot client smoke.
## Done when
- [ ] Both screens resolve the existing keys and the suite passes.
