---
id: E4.4.d
title: Debug view from Core RAM (before the PPU path)
status: todo
estimate: 45m
depends: E4.4.a
scope: unity/Assets/Scripts/Debug/; tasks/E4-unity-client/E4.4-unity/d-debug-view/
owner:
needs: unity
---

# E4.4.d Debug view

Draw players, ball, camera and score from Core RAM (positions `$0314/$0327`, `$034D/$0360`, height `$0386/$0399`, camera `$EC..$EF`) as simple shapes, so a match is playable before the PPU path is ready.
