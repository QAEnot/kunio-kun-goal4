---
id: E4.4.a
title: Unity project skeleton and ROM loading
status: done
estimate: 60m
depends: E4.0
scope: unity/; scripts/Build-UnityPlugins.ps1; tasks/E4-unity-client/E4.4-unity/a-skeleton/
owner:
needs: unity, user
---

# E4.4.a Skeleton

Unity project in `unity/` (version agreed with the developer — ask before creating), a build
script that publishes Game.Core/Game.Presentation (Release, netstandard2.1) into
`unity/Assets/Plugins/Kunio/`, a scene with a ROM file picker that validates the ROM with
`ClassicRomImage` (SHA-256) and shows the error otherwise. The ROM is never copied into the project.
