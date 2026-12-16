---
id: E27.n
title: Build the client from the Godot editor with the system .NET SDK
status: done
estimate: 30m
depends:
scope: global.json; docs/DEVELOPMENT.md; tasks/E27-editor-review/n-godot-editor-build/
owner:
assignee: claude
needs:
---

# E27.n Godot editor build

## Goal
The developer (2026-12-16): running the editor from the Godot editor fails with
`editor/editor_node.cpp:7678 - An EditorPlugin build callback failed.` Godot started from its project manager uses
the system `dotnet` (only SDK 11.0.100), which `global.json` (8.0.400, rollForward latestFeature) rejects before
MSBuild starts, so no build log is written. Make the Godot editor build work without changing the machine.

## Verify
System `dotnet build godot/Kunio.Client.csproj` succeeds; `.tools/dotnet` still selects SDK 8.0.428; the Godot
editor's headless build succeeds; smoke.
