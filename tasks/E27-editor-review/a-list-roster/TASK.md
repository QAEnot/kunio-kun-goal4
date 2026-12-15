---
id: E27.a
title: Team editor: pinned new-team button over the team list, roster sprites on the Team tab, super preview off the Team tab
status: done
estimate: 45m
depends: 
scope: godot/Scripts/TeamEditor/; godot/Scripts/Boot/RomPicker.cs; data/text/; tasks/E27-editor-review/a-list-roster/
owner:
assignee: claude
needs: rom
---

# E27.a Pinned new-team button, roster sprites

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`, `tasks/E27-editor-review/GROUP.md`,
`tasks/E7-content-mods/l-editor-edit/NOTES.md`, `tasks/E7-content-mods/r-editor-animations/NOTES.md`.

## Goal
Items 1 and 2 of the review: "Новая команда" sits over the team list (outside its scroll), and the Team tab's free area shows the
six characters of the shown team (team art, default kit, the keeper's body for the goalkeeper) standing in a neutral pose.

## Context
- `TeamEditorView` builds the list (`ItemList`) and the tool row (New / Save / Hide / Delete) on the right side's scroll.
- Frames are laid out by `TeamArtSheet.Layout(image, art, bodyTeam, character, m, keeper)`; `ArtEditorView.ArtCanvas` and
  `AnimationView` draw them. The neutral pose is the first frame of movement $00 (standing) of the T358 script (`AnimationView`).
- The trajectory preview under the characters' table moves to the supers tab (E27.c); until then it is removed from the Team tab only
  when E27.c lands, so this leaf keeps it below the roster.

## Steps
1. Left column: a header row with the "Новая команда" button (new from the selected team, as today) above the list; drop it from
   the right tool row.
2. A roster view (new control) on the Team tab: six cells, numbers and names under them, drawn at 3x with the team's art; it follows
   the draft's art live (graphics tab edits).
3. Strings RU/EN; smoke TEAM EDITOR still passes (new button path).

## Verify
Client build; `python scripts/task.py test Game.Content.Tests "TeamRegistry|Font|TextTable"`; an editor frame (Movie Maker) with the
roster visible; TEAM EDITOR smoke.

## Done when
- [ ] Button pinned over the list; roster drawn; `NOTES.md` with the frame.
