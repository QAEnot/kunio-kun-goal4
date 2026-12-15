---
id: E25.r
title: Netplay break waiting screen in the game's style (ready / don't wait / leave)
status: done
estimate: 90m
depends: E25.q
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/; src/Game.Net/; tests/Game.Net.Tests/; data/text/; docs/NETPLAY.md; tasks/E25-review-fixes/r-net-break-wait/
owner:
assignee: claude
needs:
---

# E25.r Netplay break waiting screen in the game's style

## Goal
After В игру in the half-time locker room (E25.q) every human sees a waiting screen in the UI kit: who is ready, who is absent
(health from Players), and the items Не ждать / Ждать (the BreakVote, while somebody is absent) and Выйти (leave the room); the
captains' Готов is the locker room's В игру (E25.q) and shows here. It replaces the Godot button panel of `NetMatchRunner`.

## Done when
- [ ] The panel is gone; the screen works by pad; votes shown; `NOTES.md`; NETPLAY.md §10.
