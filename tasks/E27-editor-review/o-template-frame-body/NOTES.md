# E27.o notes

## Finding (T358 image)
- The developer's screenshot is the template PNG's shared block, not the editor's frame list (E27.k removed `$26` there only).
- The shared block draws each head group's first frame; group {`$26`, `$27`} began with `$26`, whose body tiles are blank (E27.k).
- `$26` and `$27` have identical head pieces: tiles `$26-$28/$36-$38`, attributes `$52`, the same offsets; only the body differs
  (`$99...` blank vs `$9D...`). `$27` with its body is a pale figure (head and body both palette 2), as stored in the hack.

## Change
- `TeamArtSheet.HeadGroups`: `HeadGroup.Frame` is the first frame with a body among the group's frames with the first frame's
  unmirrored head key; otherwise the first frame. Only group {`$26`, `$27`} changes (now `$27`, head cells labelled `27`).
- Box, geometry, PNG size unchanged; head pixels are read from the same places, so templates exported before still import.

## Tests
- `Game.Content.Tests` "TeamArtSheet": 9/9 (new `TemplateDrawsTheGroupOfTheBodylessFrameWithABody`); a scratch probe imported a
  template exported before the change without problems (probe removed). Before/after crops compared visually.
