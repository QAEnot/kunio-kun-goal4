---
id: E28.b
title: Client weather smoke: refused start by a computer formation, play with Hard bots
status: done
estimate: 10m
depends: E28.a
scope: godot/Scripts/Boot/RomPicker.cs; tasks/E28-bot-levels/b-smoke-refusal/
owner:
assignee: claude
needs: rom
---

# E28.b Weather smoke after E28.a

## Goal
The weather smoke used bot speed Fast as its refused start; E28.a makes it playable. The refused start is now a computer team in
its own formation (F221, `MatchStarter`: 05:BD18), and the supported match plays with the Hard bots.

## Verify
`scripts/Test-GodotClient.ps1`: KUNIO SMOKE OK.
