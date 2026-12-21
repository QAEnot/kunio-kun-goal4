# E33.i Possession calls

## Changes and evidence

- [x] Direct developer request. Created the worktree and claimed a new card manually because task.py start expects an existing card on main.
- [x] Hud.Commentator.cs follows MatchReferee.Record for live possession. The carrier flag at $0492 bit 6 qualifies $04D6 and movement $10 is excluded. No calls during shootouts or dead play. ClassicBallCarry (06:8D6A) movement 03 and nonzero planar velocity (ClassicGroundMovement) select a dribble. Other holds get neutral wording.
- [x] Commentary.cs waits 18 quiet displayed steps with one carrier, shows a line for up to 60 and spaces starts by 180 on continuous possession. UI choices like the event timings, measured in steps at the selected match speed. Turnovers, loose balls and interruptions clear the line. Every event call, including a pass or clock reminder, takes priority. Added three RU and EN lines in data/text.
- [x] For these calls the existing active network nickname wins. Otherwise use the current roster row as T358Players.Who does, including Japan's second six, or the shirt number without names. ClientText, MatchRunner and NetMatchRunner supply selected mod team sheets by RAM side. Existing event calls keep their naming rules. Still predictive and sampled when the call starts. No changes to network state, gameplay, audio, reports or assets.

## Checks

- [x] CommentaryTests and HudTests passed 46/46, including an AI match with no injected events, possession cadence, event priority, loose balls, turnover, team and nickname selection, stand-ins, pauses, restarts and compact text fit. TextTests passed 6/6.
- [x] Reviewed local Classic and Wide samples in artifacts/E33.i. CheckPossession renders a controlled local player and a mock active nickname using the pack font and names. The font renders Latin letters in capitals.
- [x] Godot -Netplay -Screen classic passed with 122 matching state checks, 120 spectator checks, 322 rollbacks and no audio differences. An earlier run stalled at PickThree before match creation and was restarted. No lobby code changed.

## Follow-up

No new gameplay hypotheses. Review frequency in human matches at the different simulation rates.
