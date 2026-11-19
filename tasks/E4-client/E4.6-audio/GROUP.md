---
id: E4.6
title: Audio (APU synthesis and output)
depends:
---

# E4.6 Audio

The sound driver is already ported (`src/Game.Core/Sound/ClassicSoundDriver.cs`, E1.8): it produces APU register
writes. This group synthesises them (`src/Game.Audio`, engine-independent, floating point allowed because audio is
not simulation state) and plays them in Godot. NSF music for mods is epic E7.
