# E36.a - Classic career

## Changes
- Game.Core/Flow/ClassicCareer.cs handles Japan's offline league, the 12-player squad, the half-time handoff and a versioned between-game save. ClassicMenuScreen0F exposes the same bracket routine to both flows.
- BootMenuScreen, RomPicker, KunioSession and MatchRunner route the new menu item into Career.tscn and back from a match. CareerScreen and CareerView implement navigation, EN/RU labels (data/text), a single user://classic-career.json slot and retry on write failure.
- ClassicCareerTests and the Godot boot smoke cover progression and the UI.

## Evidence and design choices
- Existing bank 05 code supplies the opponent table ($89F9), awards ($B3DE), qualification (16 wins and 70 points, $B2C3..B2D6) and cup draw. The player can enter the cup or keep playing until opponents run out. A perfect 36 wins advances automatically.
- Resume reconstructs standings and draw from results, including the frame byte used by the draw. Player order, condition and RNG seed are separate. A match in progress is not saved. Half-time keeps live RAM and allows substitutions.
- Ending an unsuccessful 36-game campaign with a restart option is a client decision. The selection screens replace the original menu timing. Exact seed and frame parity across those screens remains unverified.

## Locker room
- CareerLocker is the locker room before kickoff and at the break. Use Up/Down and A to enter a section. Start from the locker room kicks off. In Squad press A on two positions to swap. In Talk select any starter or reserve and press A. In Tactics use Up/Down for the row, Left/Right for the value, A to apply or B to cancel. The screens share the pitch, role definitions and sprite frames with LockerRoomScreen and TacticsScreen.
- ClassicMenuScreen0D supplies the $A93C opener, $B077 random change, $B07C signed adjustment and $AB88 response lookup. See the differential evidence in E1.7.h. The low nibble at $05D5+player is called mood here. Its precise interpretation is a hypothesis. The selection, saturation, RNG and effects are native. EN/RU dialogue is new, with a coach as the speaker. One client frame selects both lines instead of emulating text-writer delays.
- Formation ($0530), game plan ($05D3), roster and mood go into ClassicStartTransition before each half. ClassicHalfTimeCondition can adjust mood again based on score, position, player and RNG. ClassicTeamStats writes the result to the corresponding field slot.
- Version 2 saves include formation and plan. Version 1 saves get the original defaults. Edits before a match are saved immediately. Retry after a failed save does not reroll a conversation. Half-time edits stay in RAM until full time.
- The developer authorized the separate font fix 9497541. The old FontTests failure reproduced in the main checkout. superjson.* are exported file comments (JsonNotes), so they are excluded from the screen-only check. The real lobby label net.med.migrating now uses three supported dots in RU and EN.

## Verification
- 16/16 passed in Game.Core.Tests (career and relevant original menus). Timed match with substitution, 128 conversations with repeated JSON round trips, old saves, valid and invalid tactics, second-half seed and formation, qualifiers, draws, elimination, both final results, exhaustion and invalid saves. Multi-game tests inject results at the native match transition.
- 40/40 passed in Game.Content.Tests (TextTests, FontTests, SuperFileTests, SuperSheetTests).
- Godot client built without warnings. Headless smoke with the classic pack selects an opponent, swaps players, talks, changes the plan, runs two short halves with a goal preset, changes formation at the break and restores the result via JSON in memory. It does not touch the user's slot. RU screenshots in artifacts/E36.a.

## Handoff
Suggested follow-up: investigate the individual items and flags in menu $0D and their localized names before adding equipment. No item effects or original dialogue assets were added. New Challenge, network rules, ROMs and release packages are unchanged.
