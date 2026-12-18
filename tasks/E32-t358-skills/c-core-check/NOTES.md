# E32.c notes (2026-12-18)

Files: `src/Game.Core/Flow/T358Skills.cs` (new: `SkillRule` Original/Hack, `T358Skills` state + ports), `Flow/MatchRules.cs`
(`SkillRule`, ctor param, default Hack; `MatchRules(MatchConfig)` gives Hack until E32.f adds the setting), `ClassicPadPoll.cs`
(`ClassicStepState.Skills`, `CurrentSkills`), `ClassicMatch.cs` (snapshot +3 bytes after the supers, load/clear, hash while active),
`ClassicAirMovement.Skill`, `ClassicPadRouter.Route`, `ClassicTeamStats.Modify`, `ClassicMatchStep.Objects` (tick);
tests `tests/Game.Core.Tests/Flow/T358SkillsTests.cs`, `ClassicPadInputTests.cs` (new `T358SkillsRouterHookAgainstRom`;
`KeeperDiveFollowsUpDownWithRules` now pins `SkillRule.Original`, it tests E25.h only).

Ported (literal, T358 disassembly 0D:A03F..A12A, 09:BD25..BDB8, 3D:6710, 12:89A0):
- A03F: Y = 2 dispatches without bit $20 and wind; $A09B needs `$0740+X`, clears it (also when the action does not match), $32 -> $48,
  $34 -> $4C, no state check. Y = 3 sets `$0785` = 1. Y = 4 only $31 -> $4A, $42 -> $4E. Y = 6 without the owner test, `Launch(1)`.
  Y = 0/1/5 unchanged. The `$0C/$0D` dispatch bytes still come from the original's table (scratch, same handler addresses).
- Router: after the rule store, `$BD45` (wind 0 Sadzhi hard-code `$052C[side]` = 0 and `$0532+X` = 2; wind 1 runner; pad left/right
  alone; `$6710` parity with `$57` bit 5 flip; airborne; action -> $32/$34) then the B712 angle store. E25.h's dive angle stays after it.
- `$0785` counted down once a field frame before the objects (with the supers tick); T5: the condition never sets skill bit $01.
- State: `$0740..$074B` and `$0785` are the original's sound RAM, so kept in `T358Skills` (12-bit mask + counter, 3 bytes) in the snapshot.

Open / hypotheses:
- The probe saw `$0785` = 1 for 4 frames; the hack's list 12:$8001..$8064 decrements it every frame (its only writer is $A0B6), so
  Core gives 1 frame. Not resolved (probe frame accounting or a repeated $41?); the reader (contact skip) is E32.d.
- T358's loader also drops the condition's HP/speed changes; only the skill bit is taken here (skills scope).
- B712 after every rule action changes `$04B0` for all human rule actions in Hack matches (literal hack behaviour).

Tests: `T358Skills|KeeperDiveFollowsUpDownWithRules` 11/11; classic/regression `ClassicReplayTests|MesenMatchStepTests|T358PassesTests|
T358SupersTests|PauseFlowTests|Pad3FreezeTests|ServerPlayTests` 40/40; Game.Net `MessageCodecTests|ResyncTests` 70/70.
