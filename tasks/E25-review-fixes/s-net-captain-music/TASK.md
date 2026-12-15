---
id: E25.s
title: Netplay match music chosen by the captains (both: one of the two at random; one: his; none: the field's default)
status: todo
estimate: 90m
depends: E25.q
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/MusicView.cs; src/Game.Net/; tests/Game.Net.Tests/; docs/NETPLAY.md; tasks/E25-review-fixes/s-net-captain-music/
owner:
assignee: claude
needs:
---

# E25.s Netplay match music chosen by the captains

## Goal
Музыка in the network locker room (Tactics phase and the half break): each captain's choice goes to the lobby (a MenuEdit); the
server resolves `$055A` for the match start and for EndBreak: both chose → one of the two at random (server's seed, part of the
confirmed history), one chose → that one, none → the field's default (0). Developer's rule, 2026-12-15.

## Done when
- [ ] Every peer plays the same tune; resolved value in Start / EndBreak; tests; `NOTES.md`; NETPLAY.md.
