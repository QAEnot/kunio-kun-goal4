# E35.a — Team skill editor

## Scope and evidence

The developer requested original moves authored by phase in the team editor, with pose selection, optional PNGs, a dash with possession, a sidestep and a transition to normal running. The presets and limits are editor design choices. No corresponding move is claimed to exist in the original game.

- Team files carry an optional `customSkills` array. The editor writes it together with the team. Each skill has a unique name, a six-character bit mask, buttons, facing-relative direction, possession condition, exit and up to 32 ordered phases. A zero mask keeps a draft in the team without affecting players. Validate overlapping triggers, frame dimensions, palette and motion ranges before writing and when loading.
- Movement and assignment data extend `TeamRecord.Canonical` only for teams with skills. Indexed frames and poses feed the presentation hash. Existing teams and ordinary snapshots stay byte-compatible. A mod with the new field requires updated clients and servers.
- The pad router uses the current roster number at $0532 + object, including Japan 2's second six, and the same four-pad window used for extended humans. The start direction is fixed by $04A3. Absolute direction uses the existing 04:B727 table. On exit, holding the combo initially produced action $10 on the next poll. Consuming the gesture now maintains the held combination per FAEE/FB19 so only a new press can act.
- Phases use the existing 06:99EB speed profiles and the $20 ground handler's movement tail (06:8409), then return to $21 or $01. Possession, pending hits, substitutions and transitions out of play can interrupt a move. No scripts, invulnerability or new ball physics.
- While a move is active, snapshots append 48 bytes, four planes with 12 entries each (skill number, roster and facing, elapsed low and high). This includes rollback and the compressed network State message. A step without these bytes clears previous cursors.
- In the T358 player layer a phase overrides the normal pose or supplies one palette-indexed frame with the team sheet geometry. The editor imports a transparent 72×64 PNG facing left, maps it to the selected player palette, and embeds the indices in the team JSON. Preview uses the movement integrator on flat ground and a slowed clock.

## Verification

- Game.Core.Tests, 39 passed including the classic pad ROM comparisons, existing ball-stand actions, both controller modes, mirrored travel, held combo, retrigger, cancellation and rollback.
- Game.Content.Tests, 31 passed including malformed input, mod save, reload, removal and separate gameplay and visual hashes.
- Game.Presentation.Tests, 2 passed including indexed pixel placement, kit slot and mirroring.
- Game.Net.Tests, 70 passed including mid-skill reconnect and per-step hash agreement.
- Godot client headless smoke passed. The editor creates a temporary team, assigns characters 1 and 3, edits a phase, round-trips PNG, saves, reloads and plays all nine steps into a run with possession. The team is removed by the smoke. No ROM or frame files are included in Git.

## Limits and follow-up

Ground moves launched by humans only. Bots have no selection policy for authored moves. The preview excludes contacts, weather and field boundaries. Animation overrides require T358 player graphics. Manual feedback on real controller timing and the visual pace of the example would inform the next editor iteration. See [Russian instructions](../../../docs/CUSTOM_SKILLS.ru.md).
