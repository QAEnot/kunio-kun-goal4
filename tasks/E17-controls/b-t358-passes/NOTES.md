# E17.b notes

## Files
- `research/notes/T358-PASSES.md`: the findings.
- `research/T358Sprites/Passes.cs` (`passes` command: `holds`, `diff`, `control`, `matrix`, `curl`, `trick`, `threshold`): possession by
  pad 0's player (object 0 runs at the ball after the kickoff pass), then the experiments.

## Main findings
- T358 kicks a pass on the press like the original; the press length does not change the pass.
- Near teammate: ground pass with a new faster table; far: lofted with a new faster table; none: the original's lob.
- No curl on passes.
- A held until the ball leaves (about 18 frames) plus a direction turns a lofted pass into a shot in that direction (8 presets, not
  backwards to the left when heading right), and that shot curls like the original's shots.

## Handoff
- E17.a's hold rule differs from T358 (hold length sets the height; curl on every pass): replace it by T358's rules if the developer
  wants T358's passes.
