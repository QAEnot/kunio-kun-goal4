---
id: E18.a
title: T358 reference captures of every non-game screen (PNG + objects + palettes)
status: todo
estimate: 60m
depends: 
scope: research/T358Sprites/; tasks/E18-t358-screens/a-t358-captures/
owner:
assignee: claude
needs: rom
---

# E18.a T358 reference captures of every non-game screen (PNG + objects + palettes)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`research/T358Sprites <t358.nes> <out> screens` writes, under `artifacts/t358/screens/`, one PNG per non-game screen
of the hack (and per sub-state where the picture changes) plus a text dump of its objects (type, frame, x, y),
nametable text rows and palette rows, so a later task can compare positions pixel by pixel.

## Context
E18 (see `GROUP.md`) makes the client's menus look like T358. `Versus.cs` (E14.q) already drives the hack from the
title to the presentation screen 02/83 and saves frames; this task generalises it to every screen outside the field.
Screen ids are `$58/$59` (`research/notes/T358.md`, "Menus and settings"): 01/09 title, 02/81 main menu, 02/85 team
select, 02/86 settings and weather, 02/83 presentation, 02/84 locker room, 02/87 tactics, 02/88 weather, 02/8B music;
the results and penalty screens are to be found (play a short match: half time 1, or poke the timer).

## Read first
- `research/T358Sprites/Versus.cs`, `Program.cs`, `Probe.cs`, `Png.cs`.
- `research/notes/T358.md` "Menus and settings"; `research/notes/T358-SPRITES.md` "Presentation screen 02/83";
  `research/notes/T358-LINEUP.md`; `research/notes/T358-PENALTIES.md`.

## Steps
1. Add `Screens.cs` with `Screens.Run(byte[] rom, string outDir)`: one scripted run (pads like `Versus`) that visits
   every screen id; on the first steady frame of each screen (no change of `$58/$59` for 60 frames) and after each
   cursor move that changes the picture, save `<id>-<state>.png` (256 × 240) and `<id>-<state>.txt` (objects of
   `$7A00..`, as `Versus` prints them, palette rows, `$05C9/$05CA`).
2. Cover the results screen and the penalty screens (PK modes of `$005E`; end of a match with penalties on).
3. Add the `screens` command to `Program.cs` and its line to the usage comment.
4. Write in `NOTES.md` the list of captured screens with their ids, how each was reached, and the screens not reached.

## Do not
- Do not write outside `artifacts/` (the tool refuses; keep that check).
- Do not commit any PNG or dump: they are ROM-derived.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2); export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe run --project research/T358Sprites -c Release -- "$MAIN/research/roms/Goal 3 NST [T358].nes" "$MAIN/artifacts/t358/screens" screens
```
Expected: a PNG and a TXT for each screen listed in Context (plus results and penalties), opened and checked by eye.

## Done when
- [ ] Every non-game screen captured or listed as not reached with the reason.
- [ ] `NOTES.md` written (files, screens, how reached, open points).
- [ ] `status: done`, owner cleared, committed with `E18.a: …`.
