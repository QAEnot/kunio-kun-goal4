# E27.t — layers and body artwork

- [x] Existing and layered artwork round-trip, isolated body edits and layers appear on screen, checks pass.

## Findings and changes

- `TeamArt`, `PixelLayers`, `PlayerCell` and `T358SpriteImage` in Game.Core/Sprites. Unmodified art remains byte-compatible with KTEAMAR1. KTEAMAR2 stores only modified pose/role entries and emblem overlays, in key order. Validated stacks hold up to eight named layers in addition to the base. Character, pose and field/keeper role are independent. Shared head tiles keep their original addressing. A body keeps the template's depth against the face and uses the player's current palette and kit.
- `TeamArtSheet` delegates pose layout to the shared compositor. `T358Players` uses the existing indexed frame renderer for modified player poses, mirrored around the same anchor. The sprite image caches loaded poses until the next art registration reset. `MenuSprites`, `TeamSelectScreen`, `TeamSelectView` and `NetTeamSelectView` show registered art and character palettes without changing gameplay team ids or kit selection.
- `SkillDraft` and `CustomSkill` keep optional editable layers next to the phase pixels and verify the two agree. Gameplay commands, movement, collision and input are unchanged.
- Godot TeamEditor ArtEditorView, Drawing, Frames, Layers and UID, ArtCanvas, AnimationView, SkillsView, Preview and Timeline. A single keeper toggle selects the variant for editing and playback. Added base and overlay editing, rename, duplicate, visibility, solo, ordering, merging, removal, reset body and layer-aware history. Player bases remain separate from overlays. Skill duplication and transfer retain their layers. PNG replacement clears old phase layers. Team template import preserves existing body and layer data.
- Updated both language tables, ART_EDITOR.ru.md, CUSTOM_SKILLS.ru.md and CONTENT_PACKS.md. New mod formats require a compatible client and server. The existing JSON size limit still applies.

## Verification

- Nes.Oracle.Tests T358SpriteImageTests passed 7/7 with the local reference ROM.

- Game.Content.Tests TeamArt, Skill, TeamRegistryTests, TextTests and SuperFileTests passed 52/52. This includes new malformed data, deep copy, legacy and layer round-trip tests. For every editor pose of the test character, both keeper and outfield base copies preserved all visible indices before editing.
- Game.Presentation.Tests T358PlayersTests passed 6/6 including a render test for mirroring, character colours, jersey slots, isolated roles and cache reset. Game.Core.Tests CustomSkillTests passed 48/48.
- RomPicker editor smoke saves and reloads a temporary team with body paint, emblem overlay and layered skill frames. It checks visibility, role changes, reset, undo, duplication, merge, delete, two-skill transfer, menu pixels and the registered pose. Project smoke and the exported Windows game and editor startup passed.
- A temporary SceneTree script delivered mouse and key events for the layer controls, changed order, undo, hidden layers, keeper isolation, committing and reopening a layered skill. Reviewed the UI at 1024×720 and 1366×768. Local screenshots and the Windows preview are under ignored artifacts/E27.t.

## Follow-up

No new gameplay hypotheses. Check the workflow on a multi-pose outfit and consider a separate tool for repeating an accessory across poses if needed. No public release or live multiplayer test.
