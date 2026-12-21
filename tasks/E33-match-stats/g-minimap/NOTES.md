# E33.g Clean minimap

## Implementation
- FieldLayer captures the surface from the low two bits of $05FB on load. HudMap draws two cached pitch backgrounds when that surface changes. A new puddle mask, a footprint or a palette flash no longer rebuilds the HUD map. The regular weather panel, field renderer, game state and network remain unchanged.
- Hud uses the 128 × 46 interior for Wide and Fill and 128 × 54 for Classic. The goal lines are 118 pixels apart. Touchlines are 40 or 46 pixels apart. The bottom margin accounts for the crop when viewing a Classic match in Fill. One-pixel boxes and a midpoint circle keep the markings symmetric. Marker outlines stay inside the panel.
- HudTests and FieldReadabilityTests check the corners, kickoff spot, dot outlines, compact HUD, layout symmetry, grass bands, steady backgrounds across wetness and a forced palette change.

## Evidence and design choices
- ClassicFieldMotion.FindBounds, 06:B89C..B8AB, ball entries give Y 48..348 and X 160..864 at the far line. Each side widens one pixel per eight rows towards the viewer. The marker transform removes that perspective. A local MatchStarter kickoff measured (512,193). The two vertical halves scale separately to put the spot at the centre.
- A dry field render at full brightness showed horizontal markings near Y 48, 96, 144, 240, 288 and 344..347. Centre circle radius about 32. The plain and dithered grass bands alternate every 16 rows from 56 to 215 and every 24 rows from 216 to 335. The map uses two close greens from those field colours, $1A and $1B. Ground and sand use dimmed dry base colours, $17 and $27. Line colours $30 and $37 follow the dry palettes.
- This is a schematic top view. Margin sizes, simplified goals, omission of fine arcs and the map's fixed surface colours are presentation decisions. Stadium paint, field fades, spectators and weather are intentionally absent. No assumptions about gameplay changed.

## Checks
- [x] Visual review on local Classic, Wide and Fill panels with grass, ground and sand. Local previews in artifacts/E33.g, including minimap-256.png, minimap-416.png and minimap-640.png. No images or private data in Git.
- [x] 46/46 presentation tests passed for HudTests, FieldReadabilityTests, CommentaryTests and ModernViewTests. The Godot headless smoke passed with the local classic pack.
- [x] After softening the grass contrast, 18/18 passed including the six ComposesTheFillCanvas cases and twelve map and marker checks.

## Handoff
No outstanding geometry questions. If marker readability needs further work, review the existing case where the ball and a human number coincide.
