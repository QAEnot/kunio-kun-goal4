# E3.1.b — Match option survey

Completed 2026-11-17. Scope: documentation and a read-only evidence checker.

## Files

- `research/notes/MATCH_OPTIONS.md`: input/derived field inventory, writers,
  readers, constraints, pre-match configuration order and unresolved semantics.
- This task's `verify_options.py`: ROM hash, 32 instruction anchors and semantic
  table checks; emits no extracted ROM data.
- `TASK.md`: completed status.

## Confirmed findings

- Menu mode setter selects four top-bit families; difficulty and player count
  have separate setters. Player count controls 1–4 pads, not 12 pitch slots.
- Team low nibble indexes one of 16 roster pointers. Conditions and roster
  numbers are distinct from object slots; control/role fields are derived.
- Random match setup can overwrite weather/ground. `05:BB66`, entered from
  the initial setup handler `05:97C3 -> 97D1`, is after those random writes but
  before rain timing (`$0603`), field/puddle/control rebuild and team stats.
- Poking an already-running A5 state with only a team or rain byte would leave
  inconsistent derived state. E2 scripts should configure before initialization
  and record all RAM interventions.
- Ground 2 clears wetness; menu wetness selections differ from intermediate
  levels reached by half-time updates.

## Evidence and validation

- Private original ROM matched its pinned SHA-256. Annotated private listings
  were absent; `asm.py` ROM fallback and the checker establish the addresses.
- `python tasks/E3-match-start/E3.1-survey/b-options-map/verify_options.py`:
  PASS (hash, 32 anchors, mode/count/wetness/team table constraints).
- Release `.NET` filtered tests `ClassicHalfTimeTests.SecondHalfSetupMatchesRom`
  and `ClassicHalfTimeTests.TeamStatsMatchRom`: 2 passed, 0 skipped; 24,000 ROM
  differential calls each (48,000 total).
- Task-system validation and whitespace validation run before commit.

## Hypotheses and unresolved questions

The complete Japanese names of mode families, all tactics/weather bit meanings,
and menu reachability of every combination are not established. The documented
hook is instruction-order evidence; E2 must still prove actual headless startup
and mode-specific behavior. The inventory covers the task's named candidates
and related configuration fields, not all RAM affecting a match.

## Handoff

E2.1.a can use this map. Prefer one-shot `05:BB66` configuration before normal
setup routines rebuild derived bytes. A later `97D4` weather intervention needs
extra reconstruction of `$0603`; merely changing `$0494` is insufficient. Keep
RAM-configured captures distinct from menu-selected reference runs. A separate
menu translation/reachability survey is appropriate before exposing a public
configuration API; no extra production changes were made here.
