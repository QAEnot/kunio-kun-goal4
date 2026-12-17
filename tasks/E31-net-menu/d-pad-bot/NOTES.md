# E31.d PadBot: notes

## Files
- `src/Game.Net/Client/PadBot.cs` (new, engine-free): the pad AI.
- `tests/Game.Net.Tests/Client/PadBotTests.cs` (new): 7 tests (6 need the local ROM, `[SkippableFact]` as the neighbours).
- Nothing else changed (no new accessor outside the card's scope).

## API
```csharp
var bot = new PadBot(seed);                       // System.Random(seed): deterministic per seed
byte pad = bot.Pad(netClient);                    // own human, client.Match.Session.Match; 0 outside a match / not a ClassicNetMatch
byte pad = bot.Pad(INetMatch match, int human);   // a ClassicNetMatch, else 0
byte pad = bot.Pad(ClassicNetMatch match, int human);
byte pad = bot.Pad(ReadOnlySpan<byte> ram, int obj);
int obj  = PadBot.ControlledObject(ClassicNetMatch match, int human);   // -1 none
```
One `PadBot` per bot human (it keeps the held button, rest and wait timers). Its clock is the frame counter `$0300` (one per
`Step`), so calling it more often than the match steps (a Godot frame without a step, a rollback tick) gives the same pad and
draws no extra random numbers (tested).

## What it reads (all from the present predicted state, `RollbackSession.Match`)
- Controlled object: `ClassicNetMatch.PositionOf(human)` (extended line-up, `HumanControl`); classic four-pad line-up: the pad
  whose `ClassicNetMatch.PadHumans` entry is the human, object `$0568+pad` (as `ClassicPadRouter`/`HumanWindow`). Side = object & 1.
- Positions: X `$0314/$0327`, Y `$034D/$0360` of objects 0-$0B and the ball $0C (as `BotTactics`, `BotKeepers`,
  `ClassicBallBounds`). Ball owned `$0492` bit 6, owner `$04D6`. Sub-screen `$59` (1 wait for kickoff, 2 play), field state `$5C`
  (bit 0 kickoff routing, bit 7 pause), mode `$57` bit 5 (shootout). No E9 typed state exists (E9 is paused), so these are the
  addresses Game.Core already reads with the same meaning; no new address was introduced.
- Goals: side 0 defends low X; goal lines X $70 / $390, posts Y $95..$F3 (06:BB89, as `BotKeepers.Rolling`); middle Y $C4.

## Buttons
- A $80 = pass, B $40 = shot (research/notes/BALL_CONTACT_AND_SHOT.md "A (pass)", "B (shot)"); also B next to an opponent
  carrier (tackle attempt). Directions: Right $01 = +X, Left $02, Down $04 = +Y, Up $08 (confirmed by the probe: pad $05 moved
  object 0 to +X +Y). Never Start $10 / Select $20 (asserted every step in the match test).
- A press lasts 4 frames, then at least 4 frames released, so the edge rule (press = raw & ~previous hold) sees it.

## Behaviour
- Kickoff (`$5C` bit 0): **confirmed** the match waits forever for the owner's human (probe: 1500 steps in `$59` = 1 with no
  A/B; 04:B850 needs an A or B press from the owner's pad). The owner's bot presses A after 20-59 frames; the others press
  nothing. Shootout: the kicker presses B after a wait. Other sub-screens, pause: 0 (held breaks end by commands).
- Carrier: towards the opponents' goal (middle Y + a seeded wobble ±$18); B within `ShotRange` ($70) of the goal line and
  near the posts' band; otherwise A with 1/150 a frame. Teammate carries: run $40 ahead of the ball. Opponent carries in our
  half and we are farther than $60: fall back to the middle of ball and own goal. Else run to the ball. Keeper: on its goal line
  ($18 in front), Y = the ball's clamped to the posts, runs at the ball only when it is within $40 and near the goal.
- Assumption (not verified): the shot/pass outcomes themselves are the game's; the bot does not aim passes.

## Tests (`python scripts/task.py test Game.Net.Tests "PadBot"`: 7 passed, 1.8 s)
- `FromTheKickoffTheBotsPlayerRunsToTheBall`: play starts at step 28 (the kicker's bot pressed A); object 3 (human 6) heads to the
  ball: distance $38 -> $1A in 20 steps.
- `ACarrierHeadsForTheOpponentsGoal(1, 0)` / `(2, 1)`: 3 carries of 8 steps each, pad and X towards high X (side 0) / low X
  (side 1), by steps 159 / 599.
- `BotsBringTheBallToAGoalAndScore`: 2500 steps 3 v 3 bots: 12 steps with the ball in a goal area, 2 goals, 3 kickoffs (play
  restarted after every goal); never Start/Select.
- `TheSameSeedPlaysTheSameMatchAndExtraCallsChangeNothing`: seed 7 twice (one run with an extra call a step): equal inputs every
  step and equal hash after 1500 steps; seed 8 differs.
- `AClassicLineUpDrivesThePadsObject`: 1 v 1 (classic pads): objects from `$0568/$0569`, human 3 none; kickoff goes through.
- `AMatchThatIsNotTheClassicOneGetsNoInput`: a fake INetMatch and a null client give 0.

## Handoff for E31.e
- In `NetSession.Tick`, per extra bot client `c` (one `PadBot` each, e.g. `new PadBot(seed + i)` kept next to `Extra[i]`):
  `Extra[i].Tick(bot.Pad(c));` instead of `SmokePad(i + 1)` (non-bot extras of the smoke keep `SmokePad`).
- `Pad(NetClient)` reads `c.Match.Session.Match` and needs a `ClassicNetMatch` there. `NetSession.Join`'s factory wraps every
  client's match in a `TappedNetMatch`; either let the factory return the bare `ClassicNetMatch` for extra clients (the tap is used
  only for `Client`, the picture), or call `bot.Pad(((TappedNetMatch)c.Match!.Session.Match).Inner, c.Match.Session.Human)`
  (guard `c.Match != null`). The first is cheaper (no step recording for bots).
- The pad is taken before `Tick` from the state of the previous tick: one tick late, harmless.
