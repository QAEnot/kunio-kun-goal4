---
id: E25.z
title: "Intro: A skips as Start does"
status: done
estimate: 15m
depends: E25.y
scope: godot/Scripts/Ui/Screens/IntroScreen.cs; tasks/E25-review-fixes/z-intro-skip-a/
owner:
assignee: claude
needs:
---

# E25.z Intro: A skips as Start does

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
Developer 2026-12-16: the intro's screens are skipped with A too. A on the logo jumps to the monk's story page, A on the story page
fades it out and opens the main menu, as Start does (E18.q).

## Steps
1. `IntroScreen.Handle`: `PadBits.Start | PadBits.A` instead of `PadBits.Start`; the same windows (logo before `StoryOpen`, story
   page from `StoryShown` to `StoryTimeout`).

## Verify
Client build and smoke (`task.py finish`).

## Done when
- [x] Step in, client builds, smoke passes; `NOTES.md`; committed with `E25.z: …`.
