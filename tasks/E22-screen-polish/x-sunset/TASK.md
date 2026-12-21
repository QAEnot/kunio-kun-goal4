---
id: E22.x
title: Use the chosen sunset artwork on the title screen
status: done
estimate: 10m
depends: E22.w
scope: godot/Art/title.png; docs/DECISIONS.md; tasks/E22-screen-polish/x-sunset/; artifacts/E22x/
owner:
assignee: codex
needs:
---

# E22.x Sunset title

## Goal
Use the developer's second preview as the title banner.

## Context
E22.w presents a 256×128 image above the three menu actions.

## Read first
- E22 GROUP.md, E22.w NOTES.md and BootView.cs.

## Steps
1. Copy the approved 2-sunset.png banner to godot/Art/title.png.
2. Compare the rendered Russian screen with the chosen preview.

## Do not
- Change menu behaviour or include the preview's pack font in the asset.

## Verify
- Run `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1` with KUNIO_SCREENSHOTS set.
- Compare e22w-title-ru.png against variants/screens/2-sunset.png.

## Done when
- [ ] The scene renders the selected picture and the smoke passes.
- [ ] NOTES.md records the checks.
