---
id: E37.g.1
title: Supply the release smoke name without reading a saved profile
status: done
estimate: 10m
depends: E37.f
scope: godot/Scripts/Net/JoinScreen.cs; tasks/E37-security/g1-smoke-name/
owner:
assignee: codex
needs:
---

# E37.g.1 Supply the release smoke name without reading a saved profile

## Goal
Allow the automated release clients to enter the room after profile isolation.

## Context
E37.g needs the signed release check. The smoke ignores the on-disk fixture and the blank name fails validation.

## Read first
- `godot/Scripts/Net/JoinScreen.cs` and `scripts/Test-UpdateRelease.ps1`.

## Steps
1. Provide the expected synthetic player name only in the two release join fixtures.
2. Leave the clipboard and disk profile alone in those fixtures.

## Do not
Do not bypass validation or change live names.

## Verify
```
python scripts/task.py test Game.Net.Tests NetConfigsTests
dotnet build godot/Kunio.Client.csproj
```
Both pass. Run the signed release pair with E37.g.

## Done when
- [ ] Synthetic names match the script and live input is unchanged.
- [ ] Tests and the integration handoff are recorded.
