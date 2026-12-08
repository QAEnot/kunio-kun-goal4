# E5.o notes

## Files
- `docs/NETPLAY.md`: revised.

## Decisions
- Inputs are per human number 1-12 (MatchConfig numbering), not per lobby slot or NES pad; a mode adapter maps them to 4 pads
  (classic line-up) or 12 (extended, E6).
- Start = MatchConfig + Series + seed (`MatchStarter.Start`), not `ClassicMatchOptions`.
- Snapshot/hash = `ClassicMatch.SaveState()/Hash()`, not the bare RAM.
- New: menu phases owned by the server (MenuEdit), commands applied before a confirmed step (ReleasePause, EndBreak,
  SetController, swaps), held half break stops the step clock.
- Disconnect: AI takes the position (command) instead of neutral input.
- Dedicated server: Linux and Windows single-file builds plus Docker.

## Open
- Time limits for held breaks and team select; late joiners; pause owner as human number (E6).

## Handoff
E5 leaves stay paused; when unpaused, update their cards from NETPLAY.md §12.
