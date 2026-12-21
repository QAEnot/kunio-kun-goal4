---
id: E41.l
title: Create catalogue controls only when the window opens
status: done
estimate: 10m
depends: E41.k
scope: godot/Scripts/TeamEditor/StadiumEditor.Presets.cs; tasks/E41-content-editor/l-catalogue-lifetime/
owner:
assignee: codex
needs:
---

## Goal
Close the workshop without orphan controls when the object catalogue has never opened.
## Context
E41.k Windows QA found leaked nodes on exit with --stadiums. A matched v0.7.0 control run was clean.
## Read first
StadiumEditor.Presets.cs and E41 GROUP.md.
## Steps
1. Allocate Godot controls when attaching them to the window.
2. Check both exit without opening the catalogue and normal usage.
## Do not
Change user data or release tags.
## Verify
Run the headless editor and Godot smoke. Inspect process stdout and stderr.
## Done when
- [x] The untouched and opened catalogue cases shut down cleanly.
