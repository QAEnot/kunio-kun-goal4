---
id: E40.d
title: Reuse imported pictures across stadiums
status: done
estimate: 35m
depends: E40.c
scope: src/Game.Content/; tests/Game.Content.Tests/; godot/Scripts/TeamEditor/; docs/CONTENT_PACKS.md; tasks/E40-stadiums/d-library/
owner:
assignee: codex
needs:
---

## Goal
Build a shared local picture library for the stadium editor.

## Context
Developer approved the E40.c follow-up. Designs must remain self-contained.

## Read first
StadiumFile, StadiumObject, StadiumEditor.Objects, StadiumEditor.Png and E40.c notes.

## Steps
Persist independent named pictures, integrate visual browsing, reuse and management, check and export.

## Do not
Commit artwork or change simulation, network or existing stadium files.

## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- scripts/Test-GodotClient.ps1

## Done when
- [x] A picture can be placed in several stadiums and removed from the library without breaking any of them.
