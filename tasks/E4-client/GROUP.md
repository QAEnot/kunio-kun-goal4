---
id: E4
title: Offline Godot client (4 local pads, classic picture and sound)
depends:
---

# E4. Offline Godot client

Milestone M1 (docs/EXECUTION_PLAN.md). Godot 4.7.2 .NET in `godot/`, minimum Windows 10. The client shows
what the original would show, plays its sound and feeds the pads; it contains no game logic.

Pipeline: Game.Core (simulation) → Game.Presentation (port of the frame code → PPU state → software PPU,
verified pixel-identical with Mesen) → 256×240 image in Godot; ClassicSoundDriver → APU writes → Game.Audio
(APU synthesis) → Godot audio.

Groups: E4.0-E4.2 done (projects, survey, software PPU); E4.3 presentation port; E4.4 Godot client;
E4.6 audio; E4.7 settings.
