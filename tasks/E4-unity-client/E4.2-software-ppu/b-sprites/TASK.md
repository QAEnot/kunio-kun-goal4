---
id: E4.2.b
title: Sprite rendering
status: todo
estimate: 60m
depends: 
scope: src/Game.Presentation/Ppu/SpriteRenderer.cs; tests/Game.Presentation.Tests/Ppu/SpriteTests.cs; tasks/E4-unity-client/E4.2-software-ppu/b-sprites/
owner:
needs: 
---

# E4.2.b Sprites

8×8 and 8×16 sprites (PPUCTRL bit 5), flip, priority behind background, 8-sprites-per-line limit (the game's flicker relies on it), sprite-0 hit if E4.1 finds it used. Tests with synthetic data.
