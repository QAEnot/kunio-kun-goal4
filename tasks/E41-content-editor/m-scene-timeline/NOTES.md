# E41.m Shared stadium timeline

StadiumTimeline and StadiumObject store optional per-layer segments. Editor choices are 60 ticks per second, 360 ticks by default, up to 3600 per cycle, 32 segments per layer and 32 keys per segment. The 120-tick event window follows the presentation clock. Segments are half-open. A matching reaction replaces the ordinary track, with team-specific goals first. Gaps hide a layer. Without a timeline, existing layer behavior stays intact. The library copies keys and resizes offsets when moving between map resolutions.

StadiumChoice binds the sampler to StadiumSkin overlays. Pictures, boards, clips, cloth, crowds and effects use local time and bounded coordinates, keeping the foreground and scoreboard masks. Static pictures with a timeline are drawn as overlays so no copy remains behind. There are no gameplay or network changes.

StadiumEditor.Scene and Tracks provide a shared preview, transport, selection, key dragging and numerical entry. Sync matches by segment order within a trigger and preserves destination paths. Invalid compound edits are rejected before updating history. Locked layers are protected. Apply records one stadium undo step. The built-in blue supporters template demonstrates a flag rising first and a banner entering 12 ticks later. Controls and format are documented in the release guide and CONTENT_PACKS.

## Verification

- Game.Content.Tests passed 251. Game.Presentation.Tests passed 327 with seven skipped. StadiumObjectTests and StadiumSkinTests cover sampling, validation, storage, copying, playback, occlusion and bounds.
- Godot smoke exercised movement, sync, events, seeking, history, discard, library and match rendering. A separate headless UI probe on an 872 × 600 timeline selected tick 60, dragged by (42, 8) and synchronized another layer.
- Exported Windows editor opened and exited cleanly. The exported client passed timeline and NSF smoke. Local artifacts/E41m holds the build, logs and a four-layer demo saved through the editor on the stands map. Music import found 14 NSF files, 845 tracks and 91 visible entries.
- A 10-second headless Brazil vs Korea test loaded the demo and reported NSF playing and stands enabled. No audio drops or underruns. The clock logged 3 and 4 dropped steps at 131 and 258 ms, then none. No manual speaker or visual assessment. No assets or binaries committed.
