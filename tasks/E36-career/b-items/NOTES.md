# E36.b - Team meeting

## Implementation
- ClassicMenuScreen0D shares the threshold (05:A7A4), two-bit reactions (B009, B084), item flags (AF5F) and all-player call (AA38) with ClassicCareer. ClassicTeamStats exposes its HP lookup. The new career save version 3 retains the full condition byte in Mood. v1 and v2 still require plain levels. A locked item in a save is invalid.
- CareerScreen, CareerLocker, CareerMeeting, CareerView and data/text provide the profile, gift and call screens. The profile uses the same PlayerCards display as tactics. A gives an item or makes a call. Left/right on the card cycles players. All actions keep the existing retry and half-time rules.
- Evidence: bank 05 item names at ADC2 by slot. HP bonuses use 01:BCFC. Movement on wet ground uses ClassicPlanarMotion, lightning protection uses ClassicActionTransition and research/notes/T358-SKILLS.md. ClassicMatchFlow.CopyControl consumes the active six players' flags. Substitutes keep theirs. Equipment that uses bits 4-5 replaces the previous selection in that group.
- The [manual transcription](https://setsumei.cloudfree.jp/famicom/nekketsusoccerleague/nekketsusoccerleague.html) describes preference and the meeting. The [game catalogue](https://w.atwiki.jp/gcmatome/pages/7443.html) describes repeatable items and contacts. Short names, call dialogue, immediate effect display and preference markers are localized adaptations. No item economy or new player preferences.

## Verification
- 20 core tests passed, including all 12 by 12 reaction fields, thresholds, active player vs substitute flags, native $0D differential and save validation. Client smoke with classic pack covered profile, conversation, gift, call, tactics and both halves. Screenshots in artifacts/E36.b. Font, translation and export tests run again by task finish.

## Handoff
E36.c covers the remaining season setup, locker utilities, draw and conclusion.
