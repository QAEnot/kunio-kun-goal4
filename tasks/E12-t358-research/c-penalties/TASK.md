---
id: E12.c
title: T358 penalty shootout: rules, kicker order, sudden death, PK modes
status: done
estimate: 60m
depends: E12.b
scope: research/notes/T358-PENALTIES.md; E12-t358-research/c-penalties/
owner:
assignee: claude
needs: rom
---

# E12.c T358 penalty shootout: rules, kicker order, sudden death, PK modes

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The penalty code of T358 is documented: start condition, attempts (6 each), kicker order with bots replaced by humans, sudden death (+1 each until unequal), the tournament and training variants (timer, bot opponent and difficulty), and the RAM it uses.

## Context
Developer (2026-12-01): 6 kicks per team, teams alternate after every kick; level -> one more kick each, score compared after each pair, until
unequal. Kickers in the order of the player numbers (1, 3, 5, 7, 9, 11 / 2, 4, 6, 8, 10, 12). The goalkeeper is controlled by the human who
plays that position in the match. A kick has 10 s of game time (training: 10 min). It ends with a goal, a catch by the goalkeeper, the ball
leaving the field, or the time; then the next player kicks. Who kicks: no humans - the bots; one human - the human and a bot in turn; two or
more - humans only. Starting line-up only, nobody from the bench. A bot goalkeeper is played by the AI.

Developer (2026-12-01): PK tournament = the same shootout as in a match, as a separate mode; PK training = endless shootout with a timer of 10 minutes of game time.

Developer's rules (2026-11-25) are the specification; T358 is the evidence of how the engine does it (animations, positions, keeper control).

## Read first
- `research/notes/T358.md`.

## Steps
1. Ask the developer the concrete questions of this card (list them in `NOTES.md` with the answers); for what they answer, use the answer plus the original ROM and skip the hack.
2. Trace a minibattle that ends tied after overtime, the PK tournament and PK training.
3. Find the shootout state machine and its RAM; list where it calls original routines.
4. Compare with the developer's rules; list differences as questions.

## Do not
- Do not port yet.

## Verify
Note complete; differences from the developer's rules listed.

## Done when
- [x] Rules and RAM documented with trace evidence.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E12.c: …`.
