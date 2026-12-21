---
id: E40.c
title: Import PNG images as movable stadium objects
status: done
estimate: 30m
depends: E40.b
scope: src/Game.Content/; tests/Game.Content.Tests/; godot/Scripts/TeamEditor/; docs/CONTENT_PACKS.md; tasks/E40-stadiums/c-png/
owner:
assignee: codex
needs:
---

## Goal
Place a custom PNG as a movable, resizable, independent stadium object.

## Context
Developer approved the E40.b follow-up. Keep existing paint import and object tools.

## Read first
StadiumFile, StadiumObject, StadiumEditor.Objects, StadiumEditor.Png and E40.b notes.

## Steps
Store and render the image, add import and placement, test round trip, export.

## Do not
Commit artwork or change simulation, network or existing designs.

## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- scripts/Test-GodotClient.ps1

## Done when
- [x] An arbitrary aspect ratio PNG can be placed, edited, saved and displayed in play without the source.
