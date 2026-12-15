---
id: E27.g
title: Custom supers in mods: loader, registry, gameplay hash, ModWriter, character's super may name a custom one
status: todo
estimate: 60m
depends: E27.f
scope: src/Game.Content/; tests/Game.Content.Tests/; docs/CONTENT_PACKS.md; tasks/E27-editor-review/g-super-loader/
owner:
assignee: claude
needs: rom
---

# E27.g Custom supers loader

## Goal
Super files of a mod load into the registry (validated by E27.e's ranges), a team's character may name a custom super (own or
another mod's), the gameplay hash covers them, `ModWriter` saves and deletes them. Steps from E27.e.
