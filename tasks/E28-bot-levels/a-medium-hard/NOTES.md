# E28.a notes

## Files
- `src/Game.Core/Flow/T358Bots.cs` (new): the hack's 16:9C20 (vector boost) and 07:A985 (walk $21 -> run $1D).
- `ClassicPlanarMotion.CalculateVector` (06:99FC), `ClassicAiOrders.RunAction` (03:8D9E), `ClassicAiTeam.ChaseAction` (03:98CC): hooks.
- `MatchRules.BotSpeed` (from `MatchConfig`), `MatchStarter` no longer rejects Medium/Hard; enum `BotSpeed` Fast/Turbo -> Medium/Hard
  (values 1/2 unchanged, so the config bytes and netplay are unchanged); strings `match.bot.medium/hard` (RU Обычные/Средние/Крутые,
  EN NORMAL/MEDIUM/HARD); godot screens, tests renamed.
- `research/notes/T358.md` "Bot speed `$070B`", `docs/DECISIONS.md`.

## Confirmed (static reading of T358, all 32 bytes of each table compared)
- Only three readers of `$070B`; two change play: the bots' vector table (+3 px per non-zero component at speed 1, +1 at speed 2 and
  for the set-piece taker) and the walk-to-run action swap at speed 2. No decision timer reads the speed.
- T358's bots get +1 px at speed 0 too; Normal keeps the original's table (developer, 2026-12-01).

## Hypotheses / open
- Not checked on the T358 machine in motion (static reading only); the swap of $21 makes the AI's own `movement == $21` checks
  (`ChaseAction` thresholds, `RunAction` $0F) see $1D, as in the hack.
- Question for the developer: should Normal take T358's +1 px too (the hack's speed 0)? Today Normal = the original.

## Tests
- `T358BotLevelTests` (new, 10 cases): table choice, boost arithmetic, the action swap, and a match of each level (seed $2468,
  6000 steps): top walking X speed of bots Normal $0B50, Medium $1150, Hard $0D50; steps in movement $1D: 0 / 0 / 7633.
- Game.Core.Tests "T358BotLevel|ClassicAi|PlanarMotion|ActionMotion|MatchConfig|MatchStarter|Versus": 173/173.
- Game.Net.Tests "Lobby|ConfigEdit": 28/28.
